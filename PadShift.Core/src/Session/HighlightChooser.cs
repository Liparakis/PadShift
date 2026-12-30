using PadShift.Core.Scene;

namespace PadShift.Core.Session;

/// <summary>Decides what the ring is on, and keeps it calm while the pointer crosses gaps and apps redraw themselves.</summary>
/// <remarks>
///     Resting on an item often makes its app change something, which marks the whole window as suspect for a moment.
///     Only scrolling moves what is under the pointer, so only scrolling hides the ring.
/// </remarks>
internal sealed class HighlightChooser {
    private const double Linger = 0.15;
    private const double ScrollSettle = 0.2;
    private const double LongestScrollDoubt = 2;
    private const double DoubtAfter = 0.4;
    private double _calmAt = double.NegativeInfinity;

    private Target? _last;
    private double _scrolledAt = double.NegativeInfinity;
    private double _seenAt = double.NegativeInfinity;

    public void Scrolled(double now) {
        (_scrolledAt, _last) = (now, null);
    }

    public void Reset() {
        _last = null;
    }

    /// <param name="chosen">What a jump chose.</param>
    /// <param name="nearby">What the pointer merely rests on.</param>
    /// <param name="isChecking">Whether a click on it waits for the app.</param>
    public (Target? Target, HighlightState State) Choose(
        Target? chosen, Target? nearby, SceneSnapshot scene, bool isChecking, double now
    ) {
        var sinceScroll = now - _scrolledAt;
        if (sinceScroll < ScrollSettle || (sinceScroll < LongestScrollDoubt && IsSuspect(nearby))) nearby = null;
        var target = chosen ?? nearby;
        if (target is not null) (_last, _seenAt) = (target, now);
        else if (now - _seenAt < Linger) target = _last;

        if (!IsSuspect(target)) _calmAt = now;
        var isDoubtful = chosen is not null && now - _calmAt > DoubtAfter;
        return (target, isChecking ? HighlightState.Checking :
            isDoubtful ? HighlightState.Suspect : HighlightState.Current);

        bool IsSuspect(Target? what) {
            return what is not null && scene.Find(what.WindowId) is { IsSuspect: true };
        }
    }
}
