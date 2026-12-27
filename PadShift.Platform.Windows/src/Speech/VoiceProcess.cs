using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;
using System.Threading.Channels;
using PadShift.Voice.Messages;

namespace PadShift.Platform.Windows.Speech;

/// <summary>Starts the voice process when it is needed, and passes messages on. Everything about sound happens over there.</summary>
/// <remarks>
/// Safe from any thread, and never waits. A process that ends or does not answer in time counts as a failure of the request it
/// had, and the next request starts a new one. <see cref="Received"/> is raised on a background thread.
/// </remarks>
/// <param name="program">The voice program. See <c>docs/VOICE.md</c>.</param>
public sealed class VoiceProcess(string? program, string models) : IDisposable
{
    // Listening ends by itself after a minute. A slow processor can take many seconds for a long one.
    private static readonly TimeSpan LongestListening = TimeSpan.FromSeconds(75), LongestThinking = TimeSpan.FromSeconds(30);
    private readonly Channel<VoiceRequest> _requests = Channel.CreateBounded<VoiceRequest>(16);
    private readonly Lock _gate = new();
    // All guarded by _gate.
    private Connection? _connection;
    private Timer? _deadline;
    private Task? _sending;
    private int _open;
    private bool _isDisposed;

    public event Action<VoiceEvent>? Received;

    public void Send(VoiceRequest request)
    {
        lock (_gate)
        {
            if (_isDisposed) return;
            _sending ??= Task.Run(SendAll);
        }

        _requests.Writer.TryWrite(request);
    }

    /// <summary>Closes the pipe, which ends the process.</summary>
    public void Dispose()
    {
        _requests.Writer.TryComplete();
        lock (_gate)
        {
            _isDisposed = true;
            _open = 0;
            _deadline?.Dispose();
            _connection?.Dispose();
            _connection = null;
        }
    }

    /// <summary>Ends the process, so that its files can be deleted. The next request starts a new one. Waits for a moment.</summary>
    public void Stop()
    {
        lock (_gate)
        {
            var process = _connection?.Process;
            _connection?.Kill();
            process?.WaitForExit(1000);
        }
    }

    private async Task SendAll()
    {
        await foreach (var request in _requests.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            try
            {
                if (Open(request) is { } connection) VoiceWire.Write(connection.Requests, request);
            }
            catch (Exception e) when (e is IOException or Win32Exception or InvalidOperationException or ObjectDisposedException)
            {
                Fail(request.Id);
            }
        }
    }

    // Only listening starts a process. For anything else there must already be one.
    private Connection? Open(VoiceRequest request)
    {
        lock (_gate)
        {
            if (_isDisposed) return null;
            if (_connection?.Process.HasExited == true) Close();
            if (request.Kind == VoiceRequestKind.Cancel)
            {
                _open = 0;
                SetDeadline(null);
            }

            if (request.Kind != VoiceRequestKind.Listen) return _connection;
            _open = request.Id;
            if (_connection is null)
            {
                var connection = _connection = new Connection(program ?? throw new InvalidOperationException("This version has no voice program."), models);
                new Thread(() => Read(connection)) { IsBackground = true, Name = "PadShift voice" }.Start();
            }

            SetDeadline(LongestListening);
            return _connection;
        }
    }

    private void Read(Connection connection)
    {
        try
        {
            while (VoiceWire.Read<VoiceEvent>(connection.Events) is { } answer)
            {
                lock (_gate)
                {
                    if (answer.Kind == VoiceEventKind.Thinking) SetDeadline(LongestThinking);
                    else if (answer.Kind != VoiceEventKind.Listening)
                    {
                        SetDeadline(null);
                        if (_open == answer.Id) _open = 0;
                    }
                }

                Received?.Invoke(answer);
            }
        }
        catch (Exception e) when (e is IOException or InvalidDataException or ObjectDisposedException)
        {
            // Handled below, as an end without an answer.
        }

        int open;
        lock (_gate)
        {
            if (_connection != connection) return;
            open = _open;
            Close();
        }

        if (open != 0) Fail(open);
    }

    private void Fail(int id)
    {
        lock (_gate)
        {
            if (_isDisposed) return;
            if (_open == id) _open = 0;
            SetDeadline(null);
        }

        Received?.Invoke(new VoiceEvent(id, VoiceEventKind.Failed, Problem: VoiceProblem.EngineFailed));
    }

    private void SetDeadline(TimeSpan? time)
    {
        _deadline ??= new Timer(_ => EndHanging());
        _deadline.Change(time ?? Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    // Reading then ends, which reports the failure.
    private void EndHanging()
    {
        lock (_gate) _connection?.Kill();
    }

    private void Close()
    {
        _connection?.Dispose();
        _connection = null;
    }

    private sealed class Connection : IDisposable
    {
        private readonly AnonymousPipeServerStream _requests = new(PipeDirection.Out, HandleInheritability.Inheritable);
        private readonly AnonymousPipeServerStream _events = new(PipeDirection.In, HandleInheritability.Inheritable);

        public Connection(string program, string models)
        {
            try
            {
                Process = Process.Start(new ProcessStartInfo(program)
                {
                    ArgumentList = { "listen", _requests.GetClientHandleAsString(), _events.GetClientHandleAsString(), models },
                    UseShellExecute = false,
                    CreateNoWindow = true,
                })!;
            }
            catch
            {
                _requests.Dispose();
                _events.Dispose();
                throw;
            }

            // Otherwise the end of the process would not be noticed.
            _requests.DisposeLocalCopyOfClientHandle();
            _events.DisposeLocalCopyOfClientHandle();
        }

        public Process Process { get; }
        public Stream Requests => _requests;
        public Stream Events => _events;

        public void Kill()
        {
            try
            {
                Process.Kill();
            }
            catch (Exception e) when (e is Win32Exception or InvalidOperationException)
            {
                // It has just ended.
            }
        }

        // The process ends by itself once its pipe is closed.
        public void Dispose()
        {
            _requests.Dispose();
            _events.Dispose();
            Process.Dispose();
        }
    }
}
