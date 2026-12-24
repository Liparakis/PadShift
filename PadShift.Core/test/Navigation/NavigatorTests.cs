using System.Numerics;
using PadShift.Core.Geometry;
using PadShift.Core.Input;
using PadShift.Core.Navigation;
using PadShift.Core.Scene;
using PadShift.Core.Settings;
using static PadShift.Core.Tests.Fixtures.SessionHarness;

namespace PadShift.Core.Tests.Navigation;

public class NavigatorTests
{
    private static readonly LabSettings Defaults = LabSettings.Default;
    private static readonly PixelRect Origin = new(0, 0, 80, 30);

    [Fact]
    public void AlignedTargetBeatsNearerDiagonalOne()
    {
        var targets = new[] { MakeTarget("diagonal", 200, 60), MakeTarget("row", 320, 0) };
        Assert.Equal("row", TargetSelector.Jump(targets, Origin, null, Direction.Right, Defaults).Chosen?.Id);
    }

    [Fact]
    public void ChoiceDoesNotDependOnOrder()
    {
        Target[] targets = [MakeTarget("b", 200, 40), MakeTarget("a", 200, -40), MakeTarget("c", 200, 300)];
        var forward = TargetSelector.Jump(targets, Origin, null, Direction.Right, Defaults);
        Array.Reverse(targets);
        var backward = TargetSelector.Jump(targets, Origin, null, Direction.Right, Defaults);
        Assert.Equal(forward.Chosen?.Id, backward.Chosen?.Id);
    }

    [Fact]
    public void OppositeDirectionReturnsToThePreviousTarget()
    {
        var wide = MakeTarget("wide", 0, 100, 1000);
        var scene = MakeScene(MakeTarget("left", 0, 0), MakeTarget("middle", 460, 0), MakeTarget("right", 900, 0), wide);
        var jumps = new JumpNavigator();
        var down = jumps.Press(scene, new Vector2(940, 15), scene.FindTarget("right"), Direction.Down, true, Defaults);
        Assert.Equal("wide", down.Selection.Chosen?.Id);
        var up = jumps.Press(scene, wide.Visible.Center, wide, Direction.Up, true, Defaults);
        Assert.Equal("right", up.Selection.Chosen?.Id);
    }

    [Fact]
    public void SecondPressAtTheEdgeCrossesButRepeatsDoNot()
    {
        var here = MakeTarget("here", 100, 100);
        var there = MakeTarget("there", 1200, 100, window: 2);
        var scene = new SceneSnapshot(1, 0,
        [
            MakeWindow(1, new PixelRect(0, 0, 1000, 1000), here),
            MakeWindow(2, new PixelRect(1000, 0, 2000, 1000), there),
        ]);
        var jumps = new JumpNavigator();
        Jump Press(bool first) => jumps.Press(scene, here.Visible.Center, here, Direction.Right, first, Defaults);
        Assert.Equal(JumpOutcome.AtEdge, Press(true).Outcome);
        Assert.Equal(JumpOutcome.AtEdge, Press(false).Outcome);
        Assert.Equal("there", Press(true).Selection.Chosen?.Id);
    }

    private static SceneWindow MakeWindow(long id, PixelRect bounds, params Target[] targets) =>
        new(id, id, "app", bounds, [bounds], id == 1) { Targets = [.. targets], IsRead = true };
}
