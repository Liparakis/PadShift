namespace PadShift.Lab.Shell;

/// <summary>
///     Lets the window draw fewer pictures a second while they cost too much, such as a page full of moving pieces that
///     fills a 4K display, or any page on a slow computer. The pointer and the buttons do not wait for the window.
/// </summary>
/// <remarks>UI thread only. It looks at all that PadShift costs, so it needs no guess of what a picture takes.</remarks>
internal sealed class DrawingPace(TimeProvider time, Func<TimeSpan> used) {
    // Shares of one processor core. Between the last two nothing changes, so the pace does not swing.
    private const double Most = 0.4, Wanted = 0.3, Little = 0.2;
    private const double Slowest = 6;

    private static readonly TimeSpan Between = TimeSpan.FromSeconds(0.5), Rest = TimeSpan.FromSeconds(2);

    private double _factor = 1;
    private (long At, TimeSpan Used) _last = (time.GetTimestamp(), used());

    /// <summary>How long to wait for the next picture. Ask before each one.</summary>
    /// <param name="usual">What looks best.</param>
    /// <param name="longest">What still looks like movement.</param>
    public TimeSpan Of(TimeSpan usual, TimeSpan longest) {
        Look();
        var wait = usual * _factor;
        return wait < longest ? wait : longest;
    }

    private void Look() {
        var passed = time.GetElapsedTime(_last.At);
        if (passed < Between) return;
        var (before, now) = (_last.Used, used());
        _last = (time.GetTimestamp(), now);
        // Nothing was drawn for a while, so what it cost says nothing about drawing.
        if (passed > Rest) {
            _factor = 1;
            return;
        }

        var share = (now - before) / passed;
        if (share > Most) _factor = Math.Min(Slowest, _factor * share / Wanted);
        else if (share < Little) _factor = Math.Max(1, _factor * 0.8);
    }
}
