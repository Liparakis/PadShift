using PadShift.Lab.Shell;

namespace PadShift.Lab.Tests.Shell;

public sealed class DrawingPaceTests {
    private static readonly TimeSpan Usual = TimeSpan.FromMilliseconds(16), Longest = TimeSpan.FromMilliseconds(66);
    private readonly Clock _clock = new();
    private TimeSpan _used;

    [Fact]
    public void AWindowThatCostsLittleKeepsItsPace() {
        Assert.Equal(Usual, After(new DrawingPace(_clock, () => _used), 0.35, 20));
    }

    [Fact]
    public void ExpensivePicturesComeLessOftenAndNeverStop() {
        var pace = new DrawingPace(_clock, () => _used);
        Assert.InRange(After(pace, 0.9, 1), Usual * 2, Usual * 4);
        Assert.Equal(Longest, After(pace, 0.9, 20));
    }

    [Fact]
    public void ThePaceComesBackWhenPicturesAreCheapAgain() {
        var pace = new DrawingPace(_clock, () => _used);
        After(pace, 0.9, 10);
        Assert.Equal(Usual, After(pace, 0.05, 20));
    }

    [Fact]
    public void AfterARestItStartsAtTheUsualPace() {
        var pace = new DrawingPace(_clock, () => _used);
        After(pace, 0.9, 10);
        _clock.Now += 10_000;
        Assert.Equal(Usual, pace.Of(Usual, Longest));
    }

    // Draws for some half seconds, each costing this share of a core.
    private TimeSpan After(DrawingPace pace, double share, int halves) {
        var wait = TimeSpan.Zero;
        for (var i = 0; i < halves; i++) {
            _clock.Now += 500;
            _used += TimeSpan.FromMilliseconds(500 * share);
            wait = pace.Of(Usual, Longest);
        }

        return wait;
    }

    private sealed class Clock : TimeProvider {
        public long Now;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => Now;
    }
}
