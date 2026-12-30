using Avalonia.Controls;
using Avalonia.Threading;

namespace PadShift.Lab.Shell;

/// <summary>Calls back for each picture of the live controller, slower where each one costs more.</summary>
internal static class LiveClock {
    private static readonly TimeSpan Usual = TimeSpan.FromMilliseconds(16),
        Calm = TimeSpan.FromMilliseconds(33),
        Longest = TimeSpan.FromMilliseconds(66);

    // Windows gets the whole window again for each picture, whatever changed. In 4K that is half of a core at the usual
    // pace.
    private const double LargePixels = 5_000_000;

    public static DispatcherTimer For(Window window, DrawingPace pace, Action show) {
        var timer = new DispatcherTimer { Interval = Usual };
        var wanted = Usual;
        timer.Tick += (_, _) => {
            show();
            timer.Interval = pace.Of(wanted, Longest);
        };
        window.SizeChanged += (_, e) => {
            var pixels = e.NewSize.Width * e.NewSize.Height * window.RenderScaling * window.RenderScaling;
            wanted = pixels > LargePixels ? Calm : Usual;
        };
        return timer;
    }
}
