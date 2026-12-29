using PadShift.Lab.Studio;

namespace PadShift.Lab.Tests.Studio;

public sealed class MotionsTests {
    private readonly MotionMemory _memory = new();

    [Fact]
    public void EveryArrivalStartsUnseenAndEndsAtRest() {
        foreach (var arrival in Enum.GetValues<Arrival>().Where(a => a != Arrival.None)) {
            Assert.Equal(0, Motions.Of(arrival, -100).Opacity);
            Assert.Equal(0, Motions.Of(arrival, 0).Opacity);
            Assert.Equal(Pose.Rest, Motions.Of(arrival, Motions.Short));
        }

        Assert.Equal(Pose.Rest, Motions.Of(Arrival.None, 0));
    }

    [Fact]
    public void EveryReactionBeginsAndEndsAtRest() {
        foreach (var reaction in Enum.GetValues<Reaction>()) {
            Assert.Equal(Pose.Rest, Motions.Of(reaction, 0));
            Assert.Equal(Pose.Rest, Motions.Of(reaction, Motions.Short));
        }
    }

    [Fact]
    public void ARoundEndsWhereItBegan() {
        foreach (var drift in Enum.GetValues<Drift>()) {
            var (first, next) = (Motions.Of(drift, 0.25), Motions.Of(drift, 7.25));
            Assert.Equal(first.Turn, next.Turn, 6);
            Assert.Equal(first.Down, next.Down, 6);
            Assert.InRange(first.Opacity, 0, 1);
        }
    }

    [Fact]
    public void APieceOnlyComesInOnceWhileItStays() {
        Assert.Equal(["a"], Look(["a"], [], 100).New);
        Assert.Equal(["b"], Look(["a", "b"], [], 200).New);
        Assert.Equal((100, null), _memory.Of("page", "a"));

        Look(["b"], [], 300);
        Assert.Equal(["a"], Look(["a", "b"], [], 400).New);
        Assert.Equal((400, null), _memory.Of("page", "a"));
    }

    [Fact]
    public void OnlyWhatBeginsWhileItIsShownIsAnEvent() {
        Assert.Empty(Look(["a"], ["Magnet"], 0).Turned);
        Assert.Empty(Look(["a"], ["Magnet"], 1).Turned);
        Assert.Equal(["!Magnet"], Look(["a"], ["!Magnet"], 2).Turned);
        Assert.Equal(["Magnet"], Look(["a"], ["Magnet"], 3).Turned);
    }

    [Fact]
    public void AnotherPageStartsAgain() {
        Look(["a"], [], 0);
        _memory.React("page", "a", 5);
        Assert.Equal((0, 5), _memory.Of("page", "a"));

        _memory.Forget();

        Assert.Equal(["a"], Look(["a"], ["Magnet"], 9).New);
        Assert.Equal((9, null), _memory.Of("page", "a"));
    }

    private (IReadOnlySet<string> New, IReadOnlySet<string> Turned) Look(string[] pieces, string[] states, long now) {
        return _memory.Look("page", pieces, states, now);
    }
}
