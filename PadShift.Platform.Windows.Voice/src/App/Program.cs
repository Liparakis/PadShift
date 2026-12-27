using System.Collections.Concurrent;
using System.IO.Pipes;
using PadShift.Platform.Windows.Voice.Engines;
using PadShift.Platform.Windows.Voice.Listening;
using PadShift.Voice.Messages;

namespace PadShift.Platform.Windows.Voice.App;

/// <summary>The voice process. It ends when PadShift does, and after a few minutes without use, which gives back all its memory.</summary>
internal static class Program
{
    private const int ListeningIntervalMs = 20;
    private static readonly TimeSpan Unused = TimeSpan.FromMinutes(3);

    /// <param name="arguments">The two pipes, which only the process that started this one can use, and the folder of the models.</param>
    public static int Main(string[] arguments)
    {
        if (arguments is not [var incoming, var outgoing, var models]) return 2;
        using var requests = new AnonymousPipeClientStream(PipeDirection.In, incoming);
        using var events = new AnonymousPipeClientStream(PipeDirection.Out, outgoing);
        using var waiting = new BlockingCollection<VoiceRequest>(boundedCapacity: 16);
        var reader = new Thread(() => Read(requests, waiting)) { IsBackground = true, Name = "PadShift voice requests" };
        reader.Start();
        try
        {
            using var session = new VoiceSession(() => new WaveMicrophone(), language => EngineChoice.Open(models, language), e => VoiceWire.Write(events, e));
            while (!waiting.IsCompleted)
            {
                if (waiting.TryTake(out var request, session.IsListening ? TimeSpan.FromMilliseconds(ListeningIntervalMs) : Unused)) session.Handle(request);
                else if (!session.IsListening) return 0;
                session.Update();
            }

            return 0;
        }
        catch (IOException)
        {
            // PadShift is gone.
            return 0;
        }
    }

    private static void Read(Stream stream, BlockingCollection<VoiceRequest> waiting)
    {
        try
        {
            while (VoiceWire.Read<VoiceRequest>(stream) is { } request) waiting.Add(request);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or ObjectDisposedException or InvalidOperationException)
        {
            // Closed, or not a message. Either way there is nothing more to do.
        }
        finally
        {
            waiting.CompleteAdding();
        }
    }
}
