using System.Diagnostics;
using System.IO.Pipes;
using System.Text;

namespace PadShift.Lab.App;

/// <summary>Lets PadShift run once. Starting it again asks the running one to show itself, open a file, or
/// quit.</summary>
internal sealed class SingleInstance : IDisposable {
    // Longer than any path in Windows.
    private const int LongestPath = 128 * 1024;
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(5);

    private readonly CancellationTokenSource _ending = new();
    private readonly Mutex _mutex;
    private readonly string _name;
    private readonly EventWaitHandle _quit;
    private readonly EventWaitHandle _show;

    public SingleInstance(string name = "PadShift.Lab") {
        var local = @"Local\" + name;
        (_quit, _show) = (
            new EventWaitHandle(false, EventResetMode.AutoReset, local + ".Quit"),
            new EventWaitHandle(false, EventResetMode.AutoReset, local + ".Show")
        );
        _mutex = new Mutex(true, local, out var isFirst);
        IsFirst = isFirst;
        // Pipes have one name for all who are signed in, unlike the others.
        using var process = Process.GetCurrentProcess();
        _name = $"{name}.Open.{process.SessionId}";
    }

    public bool IsFirst { get; }

    public void Dispose() {
        _ending.Cancel();
        _mutex.Dispose();
        _show.Dispose();
        _quit.Dispose();
    }

    public void AskToShow() {
        _show.Set();
    }

    public void AskToQuit() {
        _quit.Set();
    }

    /// <returns>Whether the running one was reached.</returns>
    public bool AskToOpen(string path) {
        try {
            using var pipe = new NamedPipeClientStream(".", _name, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            pipe.Connect(LongestWait);
            pipe.Write(Encoding.UTF8.GetBytes(path));
            return true;
        } catch (Exception e) when (e is IOException or TimeoutException or UnauthorizedAccessException) {
            return false;
        }
    }

    /// <summary>Calls back on a pool thread when another start asks for something.</summary>
    /// <param name="open">Gets the path of a file. It comes from any program of this user, so nothing about it is
    /// certain.</param>
    public void Listen(Action show, Action quit, Action<string> open) {
        ThreadPool.RegisterWaitForSingleObject(_show, (_, _) => show(), null, Timeout.Infinite, false);
        ThreadPool.RegisterWaitForSingleObject(_quit, (_, _) => quit(), null, Timeout.Infinite, true);
        _ = TakePaths(open);
    }

    // One after the other. It waits without using the processor.
    private async Task TakePaths(Action<string> open) {
        while (!_ending.IsCancellationRequested) {
            NamedPipeServerStream pipe;
            try {
                pipe = new NamedPipeServerStream(
                    _name, PipeDirection.In, 1, PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly
                );
            } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
                // Something else has the name. Files can still be added from inside PadShift.
                return;
            }

            await using (pipe) {
                try {
                    await pipe.WaitForConnectionAsync(_ending.Token).ConfigureAwait(false);
                    using var limit = CancellationTokenSource.CreateLinkedTokenSource(_ending.Token);
                    limit.CancelAfter(LongestWait);
                    if (await Read(pipe, limit.Token).ConfigureAwait(false) is { Length: > 0 } path) open(path);
                } catch (Exception e) when (e is IOException or OperationCanceledException) {
                    // It went away or said nothing. The next one gets its turn.
                }
            }
        }
    }

    private static async Task<string?> Read(Stream pipe, CancellationToken limit) {
        var (path, length) = (new byte[LongestPath], 0);
        for (
            int more; length < path.Length &&
                (more = await pipe.ReadAsync(path.AsMemory(length), limit).ConfigureAwait(false)) > 0;
        )
            length += more;
        return length < path.Length ? Encoding.UTF8.GetString(path, 0, length) : null;
    }
}
