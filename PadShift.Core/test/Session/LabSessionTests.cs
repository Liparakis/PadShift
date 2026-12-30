using System.Numerics;
using PadShift.Core.Discovery;
using PadShift.Core.Geometry;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Core.Tests.Fixtures;

namespace PadShift.Core.Tests.Session;

public class LabSessionTests {
    private const PadButtons StopButtons = PadButtons.View | PadButtons.Menu;

    [Theory]
    [InlineData(PadButtons.Menu)]
    [InlineData(PadButtons.View)]
    public void ADragEndsWhenTheButtonIsLetGoTogetherWithTheOneOfAMenu(PadButtons opener) {
        var lab = new SessionHarness();
        lab.Hold(new PadState { Buttons = PadButtons.A }, 0.7);
        lab.Hold(new PadState { Buttons = PadButtons.A | opener }, 0.8);
        Assert.Null(lab.Lab.View.Menu);
        lab.Hold(new PadState { Buttons = opener }, 0.1);
        Assert.Equal("Primary up", lab.Log[^1]);
        lab.Idle(1);
        Assert.Single(lab.Log, "Primary up");
    }

    [Fact]
    public void TriggerHoldsAndReleasesForDragging() {
        var lab = new SessionHarness();
        lab.Hold(new PadState { RightTrigger = 0.9f }, 0.3);
        Assert.Equal(["Primary down"], lab.Log);
        lab.Hold(new PadState { RightTrigger = 0.4f }, 0.1);
        Assert.Equal(["Primary down"], lab.Log);
        lab.Idle();
        Assert.Equal(["Primary down", "Primary up"], lab.Log);
    }

    [Theory]
    [InlineData("disconnect")]
    [InlineData("stop")]
    [InlineData("fullscreen")]
    [InlineData("shutdown")]
    public void HeldClickIsAlwaysReleased(string cause) {
        var lab = new SessionHarness();
        var pulling = new PadState { RightTrigger = 1 };
        lab.Hold(pulling, 0.1);
        switch (cause) {
            case "disconnect": lab.Hold(null); break;
            case "stop":
                lab.Lab.ToggleStopped();
                lab.Hold(pulling);
                break;
            case "fullscreen":
                lab.Desktop.IsFullscreenAppActive = true;
                lab.Hold(pulling);
                break;
            default: lab.Lab.Shutdown(); break;
        }

        Assert.Equal("Primary up", lab.Log[^1]);
    }

    // The platform reports no controller while the screen is locked.
    [Fact]
    public void WhatIsHeldOnTheLockScreenDoesNothingAfterIt() {
        var lab = new SessionHarness();
        var held = new PadState { RightTrigger = 1, Buttons = PadButtons.X };
        lab.Hold(new PadState { RightTrigger = 1 }, 0.1);
        lab.Hold(null, 5);
        lab.Sleep(8 * 3600);
        lab.Log.Clear();
        lab.Hold(held, 0.5);
        Assert.Empty(lab.Log);
        lab.Idle(0.1);
        Assert.Empty(lab.Log);
        lab.Hold(new PadState { RightTrigger = 1 }, 0.1);
        Assert.Equal(["Primary down"], lab.Log);
    }

    [Fact]
    public void WakingUpDoesNotThrowThePointer() {
        var lab = new SessionHarness();
        var pushed = new PadState { LeftStick = Vector2.UnitX };
        lab.Hold(pushed, 0.05);
        var before = lab.Desktop.PointerPosition;
        lab.Sleep(8 * 3600);
        lab.Hold(pushed);
        Assert.InRange(lab.Desktop.PointerPosition.X - before.X, 0, 150);
    }

    [Fact]
    public void HoldingTheStopGestureAsksOnceForTheOriginalControlsAndRunsAgain() {
        var lab = new SessionHarness();
        var asked = new List<LabCommand>();
        lab.Lab.CommandRequested += asked.Add;
        lab.Hold(new PadState { Buttons = StopButtons }, 4.5);
        Assert.Empty(asked);
        Assert.Equal(SessionState.Stopped, lab.Lab.View.State);
        lab.Hold(new PadState { Buttons = StopButtons }, 7);
        Assert.Equal([LabCommand.ResetControls], asked);
        Assert.Equal(SessionState.Running, lab.Lab.View.State);
        lab.Idle(0.1);
        Assert.Empty(lab.Log);
    }

    [Fact]
    public void StopGestureWorksWithEveryMixAndResumesWithoutStrayInput() {
        for (var abilities = Abilities.None;
             abilities <= (Abilities.Magnet | Abilities.Slowdown | Abilities.Jumps);
             abilities++) {
            var lab = new SessionHarness(abilities);
            lab.Hold(new PadState { Buttons = StopButtons }, 1.1);
            Assert.Equal(SessionState.Stopped, lab.Lab.View.State);
            lab.Idle(0.1);
            lab.Hold(new PadState { LeftStick = Vector2.UnitX, RightTrigger = 1 }, 0.2);
            Assert.Empty(lab.Log);
            lab.Hold(new PadState { Buttons = StopButtons | PadButtons.A }, 1.1);
            Assert.Equal(SessionState.Running, lab.Lab.View.State);
            lab.Idle(0.1);
            Assert.Empty(lab.Log);
        }
    }

    [Fact]
    public void FullscreenAppSilencesUntilSummoned() {
        var lab = new SessionHarness();
        lab.Desktop.IsFullscreenAppActive = true;
        lab.Tap(PadButtons.A);
        Assert.Empty(lab.Log);
        lab.Hold(new PadState { Buttons = StopButtons }, 1.1);
        Assert.Equal(SessionState.Running, lab.Lab.View.State);
    }

    [Fact]
    public void ChangedTargetIsNotClicked() {
        var lab = Hybrid();
        lab.Tap(PadButtons.Right);
        lab.Discovery.Check = CheckResult.Changed;
        lab.Tap(PadButtons.A);
        Assert.Empty(lab.Log);
        Assert.Equal(1, lab.Lab.Usage.RefusedClicks);
    }

    [Fact]
    public void TargetThatCannotBeCheckedInTimeIsNotClicked() {
        var lab = Hybrid();
        lab.Tap(PadButtons.Right);
        lab.Discovery.Check = CheckResult.Pending;
        lab.Hold(new PadState { Buttons = PadButtons.A }, 0.1);
        lab.Discovery.Check = CheckResult.Confirmed;
        lab.Hold(new PadState { Buttons = PadButtons.A }, 0.1);
        Assert.Empty(lab.Log);
    }

    [Fact]
    public void QuickPullStillClicksOnceTheCheckPasses() {
        var lab = Hybrid();
        lab.Tap(PadButtons.Right);
        lab.Discovery.Check = CheckResult.Pending;
        lab.Hold(new PadState { RightTrigger = 1 });
        lab.Idle();
        lab.Discovery.Check = CheckResult.Confirmed;
        lab.Idle();
        Assert.Equal(["Primary down", "Primary up"], lab.Log);
    }

    [Fact]
    public void PointerPlacedByHandClicksWithoutACheck() {
        var lab = Hybrid();
        lab.Tap(PadButtons.Right);
        lab.Discovery.Check = CheckResult.Changed;
        lab.Desktop.PointerPosition += new Vector2(40, 0);
        lab.Tap(PadButtons.A);
        Assert.Equal(["Primary down", "Primary up"], lab.Log);
    }

    [Fact]
    public void RingFollowsThePointerHoweverItMoved() {
        var lab = new SessionHarness(Abilities.Jumps);
        lab.Discovery.Current = SessionHarness.MakeScene(
            SessionHarness.MakeTarget("a", 480, 490, 200), SessionHarness.MakeTarget("b", 800, 490)
        );
        lab.Hold(new PadState { LeftStick = new Vector2(0.3f, 0) }, 0.05);
        Assert.Equal("a", lab.Lab.View.Highlight?.Id);

        // By mouse, and then a jump that starts from what the ring is on.
        lab.Desktop.PointerPosition = new Vector2(820, 500);
        lab.Idle(0.05);
        Assert.Equal("b", lab.Lab.View.Highlight?.Id);
        lab.Desktop.PointerPosition = new Vector2(490, 500);
        lab.Tap(PadButtons.Right);
        Assert.Equal("b", lab.Lab.View.Highlight?.Id);
        lab.Desktop.PointerPosition = new Vector2(300, 300);
        lab.Idle(0.05);
        Assert.Equal("b", lab.Lab.View.Highlight?.Id); // Stays for a moment, so crossing a gap does not flicker.
        lab.Idle(0.2);
        Assert.Null(lab.Lab.View.Highlight);
    }

    [Fact]
    public void RingDoesNotFollowTheMouseOnceReadingHasStopped() {
        var lab = Hybrid();
        lab.Tap(PadButtons.Right);
        var landed = lab.Desktop.PointerPosition;
        lab.Desktop.PointerPosition = new Vector2(10, 10);
        lab.Idle(LabSettings.Default.DiscoveryIdleSeconds + 1);
        lab.Desktop.PointerPosition = landed;
        lab.Idle(0.05);
        Assert.Null(lab.Lab.View.Highlight);
    }

    [Fact]
    public void JumpWaitsForAWindowBeingReadAndThenMoves() {
        var lab = new SessionHarness(Abilities.Jumps);
        lab.Tap(PadButtons.Right);
        Assert.True(lab.Discovery.Demand.Wanted);
        Assert.Null(lab.Lab.View.Highlight);
        lab.Discovery.Current = SessionHarness.MakeScene(SessionHarness.MakeTarget("a", 700, 490));
        lab.Idle();
        Assert.Equal("a", lab.Lab.View.Highlight?.Id);
        Assert.Empty(lab.Log);
    }

    [Fact]
    public void WindowWithoutTargetsGetsArrowKeys() {
        var lab = new SessionHarness(Abilities.Jumps);
        lab.Discovery.Current = SessionHarness.MakeScene();
        lab.Tap(PadButtons.Down);
        Assert.Equal(["Down"], lab.Log);
    }

    [Fact]
    public void CursorModelNeverAsksForDiscovery() {
        var lab = new SessionHarness();
        lab.Hold(new PadState { LeftStick = Vector2.One, Buttons = PadButtons.Up, LeftTrigger = 1 }, 0.5);
        Assert.False(lab.Discovery.Demand.Wanted);
    }

    [Fact]
    public void DiscoveryStopsAfterIdle() {
        var lab = Hybrid();
        lab.Tap(PadButtons.Right);
        Assert.True(lab.Discovery.Demand.Wanted);
        lab.Idle(LabSettings.Default.DiscoveryIdleSeconds + 0.1);
        Assert.False(lab.Discovery.Demand.Wanted);
    }

    [Fact]
    public void BackIsATapAndEscapeIsAHold() {
        var lab = new SessionHarness();
        lab.Tap(PadButtons.B);
        Assert.Equal(["Back down", "Back up"], lab.Log);
        lab.Log.Clear();
        lab.Hold(new PadState { Buttons = PadButtons.B }, 0.6);
        lab.Idle();
        Assert.Equal(["Escape"], lab.Log);
    }

    [Fact]
    public void FirstPushChoosesTheCornerAndTheNextResizes() {
        var lab = new SessionHarness();
        var held = new PadState { Buttons = PadButtons.LeftBumper };
        var push = held with { RightStick = new Vector2(0.7f, 0.7f) };
        lab.Hold(held);
        lab.Hold(push, 0.3);
        Assert.Null(lab.Desktop.LastBounds);
        lab.Hold(held, 0.05);
        lab.Hold(push, 0.3);
        var bounds = Assert.NotNull(lab.Desktop.LastBounds);
        Assert.Equal((100, 100), (bounds.Left, bounds.Top));
        Assert.True(bounds.Right > 900 && bounds.Bottom > 700);
    }

    [Fact]
    public void MaximizedWindowIsRestoredOnceBeforeItMoves() {
        var lab = new SessionHarness();
        var full = new PixelRect(0, 0, 1920, 1080);
        lab.Desktop.Window = new ActiveWindow(1, full, true);
        lab.Desktop.PointerPosition = new Vector2(500, 10);
        var held = new PadState { Buttons = PadButtons.LeftBumper };
        var move = held with { LeftStick = Vector2.UnitX };
        lab.Hold(held);
        lab.Hold(move, 0.2);
        Assert.Equal(["maximize"], lab.Log);
        Assert.Null(lab.Desktop.LastBounds);
        lab.Desktop.Window = new ActiveWindow(1, new PixelRect(100, 100, 900, 700), false);
        lab.Hold(move, 0.2);
        Assert.Equal(["maximize"], lab.Log);
        Assert.Equal(800, lab.Desktop.LastBounds?.Width);
    }

    [Fact]
    public void UncontrollableWindowIsReported() {
        var lab = new SessionHarness();
        lab.Desktop.Window = null;
        lab.Hold(new PadState { Buttons = PadButtons.LeftBumper });
        lab.Hold(new PadState { Buttons = PadButtons.LeftBumper | PadButtons.X });
        Assert.Equal(NoticeKind.Warning, lab.Lab.View.Notice?.Kind);
    }

    [Fact]
    public void HeldModifierIsShownUntilReleasedOrStopped() {
        const PadButtons modifier = PadButtons.LeftBumper;
        const InputLayer layer = InputLayer.Window;
        var lab = Hybrid();
        lab.Hold(new PadState { Buttons = modifier }, 0.05);
        Assert.Equal(layer, lab.Lab.View.Layer);
        lab.Idle();
        Assert.Equal(InputLayer.Base, lab.Lab.View.Layer);

        lab.Hold(new PadState { Buttons = modifier }, 0.05);
        lab.Hold(null);
        Assert.Equal(InputLayer.Base, lab.Lab.View.Layer);
    }

    private static SessionHarness Hybrid() {
        var lab = new SessionHarness(Abilities.Jumps);
        lab.Discovery.Current = SessionHarness.MakeScene(
            SessionHarness.MakeTarget("a", 700, 490), SessionHarness.MakeTarget("b", 900, 490)
        );
        return lab;
    }

    [Fact]
    public void APracticeTargetHoldsThePointerInPadShiftsOwnWindow() {
        float Travel(Abilities abilities) {
            var lab = new SessionHarness();
            lab.Lab.IsAppInFront = true;
            var item = SessionHarness.MakeTarget("a", 505, 440, 200, 120);
            lab.Lab.Practice = new PracticeTarget(item, abilities);
            var start = lab.Desktop.PointerPosition;
            lab.Hold(new PadState { LeftStick = new Vector2(0.5f, 0) }, 0.2);
            return lab.Desktop.PointerPosition.X - start.X;
        }

        Assert.True(Travel(Abilities.Slowdown) < Travel(Abilities.None));
    }

    [Fact]
    public void AProfileThatChangesInMidPressWaitsForTheButtonsToBeLetGo() {
        var lab = new SessionHarness();
        var swapped = lab.Lab.Settings with { Controls = ControlMap.Default.Assign(PadControl.A, PadControl.X) };
        lab.Hold(new PadState { Buttons = PadButtons.A }, 0.05);
        lab.Lab.Settings = swapped;
        lab.Hold(new PadState { Buttons = PadButtons.A }, 0.1);
        Assert.Equal(["Primary down"], lab.Log);
        lab.Idle(0.05);
        lab.Tap(PadButtons.A);
        Assert.Equal(["Primary down", "Primary up", "Secondary down", "Secondary up"], lab.Log);
    }

    [Fact]
    public void WithoutJumpsTheDPadSendsArrowsEvenWithAMagnet() {
        var lab = new SessionHarness(Abilities.Magnet);
        lab.Discovery.Current = SessionHarness.MakeScene(SessionHarness.MakeTarget("a", 700, 490));
        lab.Tap(PadButtons.Right);
        Assert.Equal(["Right"], lab.Log);
    }
}
