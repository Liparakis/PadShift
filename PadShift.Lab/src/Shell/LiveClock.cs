using Avalonia.Controls;
using Avalonia.Threading;

namespace PadShift.Lab.Shell;

/// <summary>Calls back for each picture of the live controller, slower where each one costs more.</summary>
internal static class LiveClock {
    private static readonly TimeSpan Usual = TimeSpan.FromMilliseconds(16), Calm = TimeSpan.FromMilliseconds(33);

    // Windows gets the whole window again for each picture, whatever changed. In 4K that is half of a core at the usual
    // pace.
    private const double LargePixels = 5_000_000;

    public static DispatcherTimer For(Window window, Action show) {
        var timer = new DispatcherTimer { Interval = Usual };
        timer.Tick += (_, _) => show();
        window.SizeChanged += (_, e) => {
            var pixels = e.NewSize.Width * e.NewSize.Height * window.RenderScaling * window.RenderScaling;
            timer.Interval = pixels > LargePixels ? Calm : Usual;
        };
        return timer;
    }
}
