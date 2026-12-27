using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using PadShift.Platform.Windows.Voice.Engines;
using PadShift.Platform.Windows.Voice.Listening;
using PadShift.Voice.Messages;

namespace PadShift.Platform.Windows.Voice.App;

/// <summary>The voice process. It ends when PadShift does, and after ten minutes without use.</summary>
internal static class Program {
    private const int ListeningIntervalMs = 20;

    private static readonly TimeSpan UntilRest = TimeSpan.FromSeconds(5),
        Unused = TimeSpan.FromMinutes(10),
        UnusedOnGraphicsCard = TimeSpan.FromMinutes(1);

    public static int Main(string[] arguments) {
        return arguments switch {
            // The two pipes, which only the process that started this one can use.
            ["listen", var incoming, var outgoing, var models] => Listen(incoming, outgoing, models),
            ["prepare", var downloaded, var models] => Try(() => ParakeetEngine.Prepare(downloaded, models)),
            ["graphics", var models, var card] => Try(() => ParakeetEngine.PrepareGraphicsCard(models, card)),
            ["cards"] => ListCards(),
            _ => 2
        };
    }

    // One on each line: its ID, a space and its name.
    private static int ListCards() {
        using var output = Console.OpenStandardOutput();
        foreach (var card in GraphicsCard.All()) output.Write(Encoding.UTF8.GetBytes($"{card.Id} {card.Name}\n"));
        return 0;
    }

    private static int Listen(string incoming, string outgoing, string models) {
        using var requests = new AnonymousPipeClientStream(PipeDirection.In, incoming);
        using var events = new AnonymousPipeClientStream(PipeDirection.Out, outgoing);
        using var waiting = new BlockingCollection<VoiceRequest>(16);
        var reader = new Thread(() => Read(requests, waiting))
            { IsBackground = true, Name = "PadShift voice requests" };
        reader.Start();
        try {
            using var session = new VoiceSession(
                () => new WaveMicrophone(MicrophoneChoice.Read(models)), () => new ParakeetEngine(models),
                e => VoiceWire.Write(events, e)
            );
            // Its memory is what games need, so that is given back soon.
            var unused = ParakeetEngine.UsesGraphicsCard(models) ? UnusedOnGraphicsCard : Unused;
            var isResting = false;
            while (!waiting.IsCompleted) {
                var patience = session.IsListening ? TimeSpan.FromMilliseconds(ListeningIntervalMs) :
                    isResting ? unused : UntilRest;
                if (waiting.TryTake(out var request, patience)) {
                    isResting = false;
                    session.Handle(request);
                } else if (isResting) return 0;
                else if (!session.IsListening) {
                    isResting = true;
                    Rest();
                }

                session.Update();
            }

            return 0;
        } catch (IOException) {
            // PadShift is gone.
            return 0;
        }
    }

    private static int Try(Action prepare) {
        try {
            prepare();
            return 0;
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException
                                        or InvalidDataException or GraphicsCardException) {
            return 1;
        }
    }

    // The model lies on the disk and is only mapped, so Windows can have nearly all memory back until the next
    // sentence.
    private static void Rest() {
        GC.Collect(2, GCCollectionMode.Aggressive, true, true);
        EmptyWorkingSet(GetCurrentProcess());
    }

    private static void Read(Stream stream, BlockingCollection<VoiceRequest> waiting) {
        try {
            while (VoiceWire.Read<VoiceRequest>(stream) is { } request) waiting.Add(request);
        } catch (Exception e) when (e is IOException or InvalidDataException or ObjectDisposedException
                                        or InvalidOperationException) {
            // Closed, or not a message. Either way there is nothing more to do.
        } finally {
            waiting.CompleteAdding();
        }
    }

    [DllImport("kernel32")]
    private static extern nint GetCurrentProcess();

    [DllImport("kernel32", EntryPoint = "K32EmptyWorkingSet")]
    private static extern bool EmptyWorkingSet(nint process);
}
