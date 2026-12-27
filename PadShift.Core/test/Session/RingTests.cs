using System.Numerics;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Core.Tests.Fixtures;

namespace PadShift.Core.Tests.Session;

/// <summary>The calm ring and the magnet that ends in the middle.</summary>
public class RingTests {
    [Fact]
    public void TheRingStaysCalmWhileAnAppRedrawsItself() {
        var lab = new SessionHarness(Abilities.Jumps);
        var scene = SessionHarness.MakeScene(SessionHarness.MakeTarget("a", 480, 490, 200));
        lab.Discovery.Current = scene;
        lab.Hold(new PadState { LeftStick = new Vector2(0.3f, 0) }, 0.05);
        var changed = scene with { Windows = [scene.Windows[0] with { IsSuspect = true }] };
        for (var i = 0; i < 20; i++) {
            lab.Discovery.Current = i % 2 == 0 ? changed : scene;
            lab.Idle(0.02);
            Assert.Equal(
                ("a", HighlightState.Current), (lab.Lab.View.Highlight?.Id, lab.Lab.View.HighlightState)
            );
        }

        // Scrolling moves what is under the pointer, so then it hides until the app was read again.
        lab.Discovery.Current = changed;
        lab.Hold(new PadState { RightStick = new Vector2(0, 1) }, 0.1);
        lab.Idle(0.3);
        Assert.Null(lab.Lab.View.Highlight);
        lab.Discovery.Current = scene;
        lab.Idle(0.05);
        Assert.Equal("a", lab.Lab.View.Highlight?.Id);
    }

    [Theory]
    [InlineData(540, 485)]
    [InlineData(450, 470)]
    public void TheMagnetEndsExactlyInTheMiddle(int x, int y) {
        var lab = new SessionHarness(Abilities.Magnet | Abilities.Slowdown | Abilities.Jumps);
        var target = SessionHarness.MakeTarget("a", x, y, 150, 90);
        lab.Discovery.Current = SessionHarness.MakeScene(target);
        lab.Hold(new PadState { LeftStick = new Vector2(0.4f, 0) }, 0.04);
        lab.Idle(0.4);
        Assert.True(
            Vector2.Distance(target.Bounds.Center, lab.Desktop.PointerPosition) < 0.5f,
            lab.Desktop.PointerPosition.ToString()
        );
        Assert.Equal("a", lab.Lab.View.Highlight?.Id);
    }

    [Fact]
    public void TheDPadJumpsInTheMagneticModel() {
        var lab = new SessionHarness(Abilities.Magnet | Abilities.Slowdown | Abilities.Jumps);
        var target = SessionHarness.MakeTarget("a", 900, 480);
        lab.Discovery.Current = SessionHarness.MakeScene(target);
        lab.Tap(PadButtons.Right);
        Assert.Equal(target.Bounds.Center, lab.Desktop.PointerPosition);
        Assert.Empty(lab.Log);
    }

    [Fact]
    public void AJumpRightAfterTheStickIsNotPulledBackByTheMagnet() {
        var lab = new SessionHarness(Abilities.Magnet | Abilities.Slowdown | Abilities.Jumps);
        var next = SessionHarness.MakeTarget("next", 900, 480);
        lab.Discovery.Current = SessionHarness.MakeScene(SessionHarness.MakeTarget("a", 480, 480, 100), next);
        lab.Hold(new PadState { LeftStick = new Vector2(0.4f, 0) }, 0.04);
        lab.Idle(0.02);
        lab.Tap(PadButtons.Right);
        lab.Idle(0.3);
        Assert.Equal(next.Bounds.Center, lab.Desktop.PointerPosition);
        Assert.Equal("next", lab.Lab.View.Highlight?.Id);
    }
}
