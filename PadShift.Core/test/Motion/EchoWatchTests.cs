using System.Numerics;
using PadShift.Core.Motion;

namespace PadShift.Core.Tests.Motion;

public sealed class EchoWatchTests {
    private readonly EchoWatch _watch = new();
    private double _now;

    [Fact]
    public void APointerThatFollowsTheScrollStickInTwoDirectionsIsTold() {
        Assert.False(Push(new Vector2(0, 1), new Vector2(0, 2)));
        Assert.True(Push(new Vector2(0, -1), new Vector2(0, -2)));
        // Not again right away.
        Assert.False(Push(new Vector2(0, 1), new Vector2(0, 2)));
        Assert.False(Push(new Vector2(0, -1), new Vector2(0, -2)));
    }

    [Fact]
    public void ScrollingAloneAndAHandOnTheMouseAreFine() {
        Assert.False(Push(new Vector2(0, 1), Vector2.Zero));
        // The mouse happens to go the same way once, then another way.
        Assert.False(Push(new Vector2(0, 1), new Vector2(0, 2)));
        Assert.False(Push(new Vector2(0, -1), new Vector2(2, 1)));
        Assert.False(Push(new Vector2(0, -1), new Vector2(0, 2)));
    }

    [Fact]
    public void ThePointerStickMayMoveThePointer() {
        Assert.False(Push(new Vector2(0, 1), new Vector2(0, 2), Vector2.UnitY));
        Assert.False(Push(new Vector2(0, -1), new Vector2(0, -2), -Vector2.UnitY));
    }

    private bool Push(Vector2 stick, Vector2 moved, Vector2 pointing = default) {
        var told = false;
        for (var i = 0; i < 100; i++) told |= _watch.Check(moved, stick, pointing, _now += 0.004);
        _watch.Check(default, default, default, _now);
        return told;
    }
}
