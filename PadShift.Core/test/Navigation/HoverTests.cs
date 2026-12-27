using System.Numerics;
using PadShift.Core.Geometry;
using PadShift.Core.Input;
using PadShift.Core.Navigation;
using PadShift.Core.Scene;
using PadShift.Core.Settings;
using PadShift.Core.Tests.Fixtures;

namespace PadShift.Core.Tests.Navigation;

/// <summary>What the ring is on while the pointer moves between items and along a title bar.</summary>
public sealed class HoverTests {
    private static SceneSnapshot WithTitleBar(params Target[] targets) {
        var scene = SessionHarness.MakeScene(targets);
        return scene with { Windows = [scene.Windows[0] with { HasTitleBar = true }] };
    }

    private static SessionHarness Start(
        SceneSnapshot scene,
        float x,
        float y,
        Abilities abilities = Abilities.Magnet | Abilities.Slowdown | Abilities.Jumps
    ) {
        var lab = new SessionHarness(abilities);
        lab.Discovery.Current = scene;
        lab.Desktop.MovePointer(new Vector2(x, y));
        return lab;
    }

    [Fact]
    public void JustPastAnItemTheNextOneAheadIsChosen() {
        var scene = SessionHarness.MakeScene(
            SessionHarness.MakeTarget("old", 400, 480), SessionHarness.MakeTarget("next", 520, 480)
        );
        var hover = new HoverFinder();
        foreach (var x in new[] { 440, 460, 479 })
            Assert.Equal("old", hover.Find(scene, new Vector2(x, 495), 60, 40)?.Id);
        Assert.Equal("next", hover.Find(scene, new Vector2(490, 495), 60, 40)?.Id);
        // Going back, the old item is the one ahead.
        Assert.Equal("next", hover.Find(scene, new Vector2(530, 495), 60, 40)?.Id);
        Assert.Equal("old", hover.Find(scene, new Vector2(510, 495), 60, 40)?.Id);
    }

    [Fact]
    public void LettingGoBetweenTwoItemsLandsOnTheOneAhead() {
        var next = SessionHarness.MakeTarget("next", 540, 480);
        var lab = Start(SessionHarness.MakeScene(SessionHarness.MakeTarget("old", 400, 480), next), 440, 495);
        for (var i = 0; i < 200 && lab.Desktop.PointerPosition.X < 493; i++)
            lab.Hold(new PadState { LeftStick = new Vector2(0.5f, 0) });
        Assert.InRange(lab.Desktop.PointerPosition.X, 480, 512);
        lab.Idle(0.4);
        Assert.Equal(next.Bounds.Center, lab.Desktop.PointerPosition);
    }

    [Fact]
    public void AnItemDoesNotSlowThePointerThatLeavesIt() {
        var stick = new PadState { LeftStick = new Vector2(0.5f, 0) };
        var free = Start(SessionHarness.MakeScene(), 500, 495);
        var held = Start(SessionHarness.MakeScene(SessionHarness.MakeTarget("a", 400, 480, 200)), 500, 495);
        free.Hold(stick, 0.1);
        held.Hold(stick, 0.1);
        Assert.InRange(free.Desktop.PointerPosition.X - held.Desktop.PointerPosition.X, -4, 4);
    }

    [Theory]
    [InlineData(Abilities.Magnet | Abilities.Slowdown | Abilities.Jumps)]
    [InlineData(Abilities.Jumps)]
    public void ThePointerRestsOnATitleBarNextToAButton(Abilities abilities) {
        var lab = Start(
            WithTitleBar(
                SessionHarness.MakeTarget("tab", 100, 0, 200, 40), SessionHarness.MakeTarget("close", 900, 0, 46, 40)
            ), 820, 20, abilities
        );
        lab.Hold(new PadState { LeftStick = new Vector2(0.4f, 0) }, 0.06);
        var where = lab.Desktop.PointerPosition;
        Assert.InRange(where.X, 821, 889);
        lab.Idle(0.3);
        // It glides to a stop, and nothing pulls it to the button.
        Assert.InRange(Vector2.Distance(where, lab.Desktop.PointerPosition), 0, 8);
        var ring = lab.Lab.View.Highlight;
        Assert.True(TitleBar.Is(ring));
        Assert.Equal((300, 900, 40), (ring!.Visible.Left, ring.Visible.Right, ring.Visible.Bottom));
    }

    [Fact]
    public void AJumpFromATitleBarStartsAtThePointer() {
        var near = SessionHarness.MakeTarget("near", 780, 100);
        var lab = Start(WithTitleBar(near, SessionHarness.MakeTarget("middle", 960, 100)), 820, 20, Abilities.Jumps);
        lab.Hold(new PadState { LeftStick = new Vector2(0.3f, 0) }, 0.02);
        lab.Tap(PadButtons.Down);
        Assert.Equal("near", lab.Lab.View.Highlight?.Id);
    }

    // Two keys side by side, as on the on-screen keyboard.
    private static readonly Target Key = SessionHarness.MakeTarget("key", 400, 480, 70, 70);
    private static readonly Target NextKey = SessionHarness.MakeTarget("next", 470, 480, 70, 70);

    [Fact]
    public void PushingAwayFromAnItemPullsTowardTheNextOne() {
        var stick = new PadState { LeftStick = new Vector2(0.4f, 0) };
        var alone = Start(SessionHarness.MakeScene(Key), 435, 515);
        var beside = Start(SessionHarness.MakeScene(Key, NextKey), 435, 515);
        alone.Hold(stick, 0.06);
        beside.Hold(stick, 0.06);
        Assert.True(
            beside.Desktop.PointerPosition.X - 435 > 1.5f * (alone.Desktop.PointerPosition.X - 435),
            $"{beside.Desktop.PointerPosition} {alone.Desktop.PointerPosition}"
        );
    }

    [Theory]
    [InlineData(438, "key")]
    [InlineData(456, "next")]
    public void LettingGoReturnsOnlyFromNearTheMiddle(float x, string expected) {
        var lab = Start(SessionHarness.MakeScene(Key, NextKey), x, 515);
        lab.Hold(new PadState { LeftStick = new Vector2(0.25f, 0) }, 0.01);
        lab.Idle(0.4);
        Assert.Equal(expected, lab.Lab.View.Highlight?.Id);
        Assert.Equal((expected == "key" ? Key : NextKey).Bounds.Center, lab.Desktop.PointerPosition);
    }

    [Fact]
    public void AheadIgnoresWhatLiesToTheSide() {
        var below = SessionHarness.MakeTarget("below", 400, 560, 70, 70);
        var from = new Vector2(435, 515);
        Assert.Equal("next", TargetSelector.Ahead([Key, NextKey, below], from, new Vector2(1, 0), 60, "key")?.Id);
        Assert.Equal("below", TargetSelector.Ahead([Key, NextKey, below], from, new Vector2(0, 1), 60, "key")?.Id);
        Assert.Null(TargetSelector.Ahead([Key, NextKey, below], from, new Vector2(-1, 0), 60, "key"));
        Assert.Null(TargetSelector.Ahead([Key, NextKey], from, new Vector2(1, 0), 20, "key"));
    }

    [Fact]
    public void AHoverBarCountsOnlyWhileThePointerIsOverItsRow() {
        var bar = SessionHarness.MakeTarget("bar", 400, 495, 28, 28) with {
            HoverRow = new PixelRect(100, 500, 900, 700)
        };
        var scene = SessionHarness.MakeScene(bar);
        Assert.Null(new HoverFinder().Find(scene, new Vector2(414, 480), 60, 0));
        Assert.Equal("bar", new HoverFinder().Find(scene, new Vector2(414, 540), 60, 0)?.Id);
        Assert.Equal("bar", new HoverFinder().Find(scene, new Vector2(414, 497), 60, 0)?.Id);
        Assert.Empty(JumpNavigator.GroupTargets(scene, scene.Windows[0].GroupId, new Vector2(414, 300), out _));
    }

    [Fact]
    public void ContentBelowAShortTitleBarIsNotPartOfIt() {
        var list = SessionHarness.MakeTarget("list", 0, 32, 72, 40);
        var window = WithTitleBar(list).Windows[0];
        Assert.Equal(
            (0, 32),
            (TitleBar.At(window, [list], new Vector2(40, 10), 40)!.Visible.Left,
                TitleBar.At(window, [list], new Vector2(40, 10), 40)!.Visible.Bottom)
        );
        Assert.Null(TitleBar.At(window, [list], new Vector2(500, 36), 40));
    }

    [Fact]
    public void OnlyWindowsWithATitleBarHaveOne() {
        var target = SessionHarness.MakeTarget("a", 500, 0, 40, 40);
        var scene = WithTitleBar(target);
        Assert.Null(TitleBar.At(SessionHarness.MakeScene(target).Windows[0], [target], new Vector2(200, 10), 40));
        Assert.NotNull(TitleBar.At(scene.Windows[0], [target], new Vector2(200, 10), 40));
        Assert.Null(TitleBar.At(scene.Windows[0], [target], new Vector2(200, 41), 40));
        Assert.Null(TitleBar.At(scene.Windows[0], [target], new Vector2(200, 10), 0));
    }
}
