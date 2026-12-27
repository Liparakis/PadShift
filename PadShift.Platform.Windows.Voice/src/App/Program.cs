using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using PadShift.Platform.Windows.Voice.Engines;
using PadShift.Platform.Windows.Voice.Listening;
using PadShift.Voice.Messages;

namespace PadShift.Platform.Windows.Voice.App;

/// <summary>The voice process. It ends when PadShift does, and after ten minutes without use.</summary>
internal static class Program
{
    private const int ListeningIntervalMs = 20;
    private static readonly TimeSpan UntilRest = TimeSpan.FromSeconds(5), Unused = TimeSpan.FromMinutes(10), UnusedOnGraphicsCard = TimeSpan.FromMinutes(1);

    /// <param name="arguments">
    /// The two pipes, which only the process that started this one can use, and the folder of the models. Or "prepare", the folder of
    /// what was downloaded, and that of the models. Or "graphics", the folder of the models and
    /// a graphics card. Or "cards", which writes one graphics card on each line: what it is called here, a space, and its name.
    /// </param>
    public static int Main(string[] arguments)
    {
        if (arguments is ["cards"])
        {
            using var output = Console.OpenStandardOutput();
            foreach (var found in GraphicsCard.All()) output.Write(Encoding.UTF8.GetBytes($"{found.Id} {found.Name}\n"));
            return 0;
        }

        if (arguments is ["graphics", var folder, var card]) return Try(() => ParakeetEngine.PrepareGraphicsCard(folder, card));
        if (arguments is not [var incoming, var outgoing, var models]) return 2;
        if (incoming == "prepare") return Try(() => ParakeetEngine.Prepare(outgoing, models));
        using var requests = new AnonymousPipeClientStream(PipeDirection.In, incoming);
        using var events = new AnonymousPipeClientStream(PipeDirection.Out, outgoing);
        using var waiting = new BlockingCollection<VoiceRequest>(boundedCapacity: 16);
        var reader = new Thread(() => Read(requests, waiting)) { IsBackground = true, Name = "PadShift voice requests" };
        reader.Start();
        try
        {
            using var session = new VoiceSession(() => new WaveMicrophone(), () => new ParakeetEngine(models), e => VoiceWire.Write(events, e));
            // Its memory is what games need, so that is given back soon.
            var unused = ParakeetEngine.UsesGraphicsCard(models) ? UnusedOnGraphicsCard : Unused;
            var isResting = false;
            while (!waiting.IsCompleted)
            {
                var patience = session.IsListening ? TimeSpan.FromMilliseconds(ListeningIntervalMs) : isResting ? unused : UntilRest;
                if (waiting.TryTake(out var request, patience))
                {
                    isResting = false;
                    session.Handle(request);
                }
                else if (isResting) return 0;
                else if (!session.IsListening)
                {
                    isResting = true;
                    Rest();
                }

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

    private static int Try(Action prepare)
    {
        try
        {
            prepare();
            return 0;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or InvalidDataException or GraphicsCardException)
        {
            return 1;
        }
    }

    // The model lies on the disk and is only mapped, so Windows can have nearly all memory back until the next sentence.
    private static void Rest()
    {
        GC.Collect(2, GCCollectionMode.Aggressive, true, true);
        EmptyWorkingSet(GetCurrentProcess());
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

    [DllImport("kernel32")] private static extern nint GetCurrentProcess();
    [DllImport("kernel32", EntryPoint = "K32EmptyWorkingSet")] private static extern bool EmptyWorkingSet(nint process);
}
