using System.Numerics;
using PadShift.Core.Geometry;
using PadShift.Core.Input;
using PadShift.Core.Navigation;
using PadShift.Core.Scene;
using PadShift.Core.Settings;
using static PadShift.Core.Tests.Fixtures.SessionHarness;

namespace PadShift.Core.Tests.Navigation;

public class NavigatorTests {
    private static readonly LabSettings Defaults = LabSettings.Default;
    private static readonly PixelRect Origin = new(0, 0, 80, 30);

    [Fact]
    public void AlignedTargetBeatsNearerDiagonalOne() {
        var targets = new[] { MakeTarget("diagonal", 200, 60), MakeTarget("row", 320, 0) };
        Assert.Equal("row", TargetSelector.Jump(targets, Origin, null, Direction.Right, Defaults).Chosen?.Id);
    }

    [Fact]
    public void ChoiceDoesNotDependOnOrder() {
        Target[] targets = [MakeTarget("b", 200, 40), MakeTarget("a", 200, -40), MakeTarget("c", 200, 300)];
        var forward = TargetSelector.Jump(targets, Origin, null, Direction.Right, Defaults);
        Array.Reverse(targets);
        var backward = TargetSelector.Jump(targets, Origin, null, Direction.Right, Defaults);
        Assert.Equal(forward.Chosen?.Id, backward.Chosen?.Id);
    }

    [Fact]
    public void OppositeDirectionReturnsToThePreviousTarget() {
        var wide = MakeTarget("wide", 0, 100, 1000);
        var scene = MakeScene(
            MakeTarget("left", 0, 0), MakeTarget("middle", 460, 0), MakeTarget("right", 900, 0), wide
        );
        var jumps = new JumpNavigator();
        var down = jumps.Press(
            scene, new Vector2(940, 15), scene.Windows.SelectMany(w => w.Targets).Single(t => t.Id == "right"),
            Direction.Down, true, Defaults
        );
        Assert.Equal("wide", down.Selection.Chosen?.Id);
        var up = jumps.Press(scene, wide.Visible.Center, wide, Direction.Up, true, Defaults);
        Assert.Equal("right", up.Selection.Chosen?.Id);
    }

    [Fact]
    public void SecondPressAtTheEdgeCrossesButRepeatsDoNot() {
        var here = MakeTarget("here", 100, 100);
        var there = MakeTarget("there", 1200, 100, window: 2);
        var scene = new SceneSnapshot(
            1, 0,
            [
                MakeWindow(1, new PixelRect(0, 0, 1000, 1000), here),
                MakeWindow(2, new PixelRect(1000, 0, 2000, 1000), there)
            ]
        );
        var jumps = new JumpNavigator();

        Jump Press(bool first) {
            return jumps.Press(scene, here.Visible.Center, here, Direction.Right, first, Defaults);
        }

        Assert.Equal(JumpOutcome.AtEdge, Press(true).Outcome);
        Assert.Equal(JumpOutcome.AtEdge, Press(false).Outcome);
        Assert.Equal("there", Press(true).Selection.Chosen?.Id);
    }

    [Fact]
    public void AListIsOnlyLeftSidewaysByAnotherPress() {
        // Two servers with the channels next to them. The server above is not read yet.
        var server = MakeTarget("server", 12, 200, 48, 48);
        var below = MakeTarget("below", 12, 256, 48, 48);
        var above = MakeTarget("above", 12, 144, 48, 48);
        var channel = MakeTarget("channel", 80, 140, 220, 32);
        var jumps = new JumpNavigator();

        Jump Press(bool first, params Target[] targets) {
            return jumps.Press(
                MakeScene(targets), server.Visible.Center, server, Direction.Up, first, Defaults
            );
        }

        Assert.Equal(JumpOutcome.AtEdge, Press(true, server, below, channel).Outcome);
        Assert.Equal(JumpOutcome.AtEdge, Press(false, server, below, channel).Outcome);
        Assert.Equal("above", Press(true, server, below, channel, above).Selection.Chosen?.Id);
        Assert.Equal(JumpOutcome.AtEdge, Press(true, server, below, channel).Outcome);
        Assert.Equal("channel", Press(true, server, below, channel).Selection.Chosen?.Id);

        // Without a list there is nothing to stay in.
        Assert.Equal("channel", Press(true, server, channel).Selection.Chosen?.Id);
    }

    [Fact]
    public void AWindowInTheWayIsEnteredInsteadOfJumpedOver() {
        // Icons on both sides of the desktop, and a window over the middle.
        var left = MakeTarget("left", 20, 500);
        var right = MakeTarget("right", 1800, 500);
        var top = MakeTarget("top", 1800, 20);
        var button = MakeTarget("button", 900, 300, window: 2);

        SceneSnapshot Scene(params Target[] inside) {
            return new SceneSnapshot(
                1, 0,
                [
                    new SceneWindow(
                        2, 2, "app", new PixelRect(500, 200, 1400, 800), [new PixelRect(500, 200, 1400, 800)], true
                    ) { Targets = [.. inside], IsRead = inside.Length > 0 },
                    new SceneWindow(
                        1, 1, "explorer", new PixelRect(0, 0, 2000, 1000),
                        [new PixelRect(0, 0, 500, 1000), new PixelRect(1400, 0, 2000, 1000)], false
                    ) { Targets = [left, right, top], IsRead = true }
                ]
            );
        }

        string? Right(SceneSnapshot scene) {
            return new JumpNavigator()
                   .Press(scene, left.Visible.Center, left, Direction.Right, true, Defaults)
                   .Selection.Chosen?.Id;
        }

        Assert.Equal("button", Right(Scene(button)));
        Assert.Equal("window:2", Right(Scene()));
        Assert.Equal(
            "top",
            new JumpNavigator().Press(Scene(button), right.Visible.Center, right, Direction.Up, true, Defaults)
                               .Selection.Chosen?.Id
        );
    }

    private static SceneWindow MakeWindow(long id, PixelRect bounds, params Target[] targets) {
        return new SceneWindow(id, id, "app", bounds, [bounds], id == 1) { Targets = [.. targets], IsRead = true };
    }
}
