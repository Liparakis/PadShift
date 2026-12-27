using PadShift.Core.Geometry;
using System.Numerics;
using PadShift.Core.Input;
using PadShift.Core.Settings;
using PadShift.Core.Tests.Fixtures;

namespace PadShift.Core.Tests.Input;

public class LayerArbiterTests {
    private const PadButtons LB = PadButtons.LeftBumper;
    private readonly SessionHarness _lab = new();

    [Fact]
    public void ReleasingLbAloneSwitchesTab() {
        _lab.Hold(new PadState { Buttons = LB }, 0.3);
        Assert.Empty(_lab.Log);
        _lab.Idle();
        Assert.Equal(["PreviousTab"], _lab.Log);
    }

    [Fact]
    public void ChordActsInTheSameUpdateAndCancelsTheTab() {
        _lab.Hold(new PadState { Buttons = LB });
        _lab.Hold(new PadState { Buttons = LB | PadButtons.Left });
        Assert.Equal(new PixelRect(0, 0, 1000, 1000), _lab.Desktop.LastBounds);
        _lab.Idle(0.1);
        Assert.Empty(_lab.Log);
    }

    [Fact]
    public void ChordWorksWhenBothArriveTogether() {
        _lab.Hold(new PadState { Buttons = LB | PadButtons.Right });
        Assert.Equal(new PixelRect(1000, 0, 2000, 1000), _lab.Desktop.LastBounds);
        Assert.Empty(_lab.Log);
    }

    [Fact]
    public void DriftingStickDoesNotTriggerTheChord() {
        var drift = new Vector2(0.2f, 0.1f);
        _lab.Hold(new PadState { LeftStick = drift, RightStick = drift }, 0.1);
        _lab.Hold(new PadState { Buttons = LB, LeftStick = drift, RightStick = drift }, 0.3);
        _lab.Hold(new PadState { LeftStick = drift });
        Assert.Contains("PreviousTab", _lab.Log);
        Assert.Null(_lab.Desktop.LastBounds);
    }

    [Fact]
    public void DriftingStickCanStillMoveTheWindow() {
        _lab.Desktop.PointerPosition = new Vector2(500, 110);
        _lab.Hold(new PadState { LeftStick = new Vector2(0.2f, 0) }, 0.1);
        _lab.Hold(new PadState { Buttons = LB, LeftStick = new Vector2(0.2f, 0) }, 0.05);
        _lab.Hold(new PadState { Buttons = LB, LeftStick = new Vector2(0.9f, 0) }, 0.2);
        Assert.True(_lab.Desktop.LastBounds?.Left > 100);
    }

    [Fact]
    public void StickInUseBeforeLbKeepsMovingThePointer() {
        var stick = new Vector2(0.8f, 0);
        _lab.Hold(new PadState { LeftStick = stick }, 0.1);
        var before = _lab.Desktop.PointerPosition.X;
        _lab.Hold(new PadState { Buttons = LB, LeftStick = stick }, 0.1);
        Assert.True(_lab.Desktop.PointerPosition.X > before + 10);
        Assert.Null(_lab.Desktop.LastBounds);
        _lab.Hold(new PadState { LeftStick = stick });
        Assert.Contains("PreviousTab", _lab.Log);
    }

    [Fact]
    public void StickHeldFromTheWindowLayerDoesNotMoveThePointerAfterward() {
        var stick = new Vector2(0.9f, 0);
        _lab.Hold(new PadState { Buttons = LB }, 0.02);
        _lab.Hold(new PadState { Buttons = LB, LeftStick = stick }, 0.1);
        var before = _lab.Desktop.PointerPosition;
        _lab.Hold(new PadState { LeftStick = stick }, 0.2);
        Assert.Equal(before, _lab.Desktop.PointerPosition);
        _lab.Idle();
        _lab.Hold(new PadState { LeftStick = stick }, 0.1);
        Assert.True(_lab.Desktop.PointerPosition.X > before.X);
    }

    [Fact]
    public void ButtonHeldBeforeLbIsNotAChord() {
        _lab.Hold(new PadState { Buttons = PadButtons.Up }, 0.02);
        _lab.Log.Clear();
        _lab.Hold(new PadState { Buttons = PadButtons.Up | LB }, 0.1);
        _lab.Hold(new PadState { Buttons = PadButtons.Up });
        Assert.Equal(["PreviousTab"], _lab.Log);
    }

    [Fact]
    public void ClickingWithLbHeldCancelsTheTab() {
        _lab.Hold(new PadState { Buttons = LB });
        _lab.Hold(new PadState { Buttons = LB, RightTrigger = 1 }, 0.02);
        _lab.Idle(0.1);
        Assert.Equal(["Primary down", "Primary up"], _lab.Log);
    }

    [Fact]
    public void HoldingLbForLongIsNotATap() {
        _lab.Hold(new PadState { Buttons = LB }, 0.8);
        _lab.Idle(0.5);
        Assert.Empty(_lab.Log);
    }

    [Fact]
    public void LbCanHaveADoubleTapWithoutDelayingTheWindowControls() {
        var ran = new List<string>();
        _lab.Lab.ActionRequested += ran.Add;
        _lab.Lab.Settings = LabSettings.Default with {
            Controls = ControlMap.Default.WithGesture(
                new PadGesture(GestureKind.DoubleTap, PadControl.LeftBumper), "user:action/00ff"
            )
        };
        _lab.Idle(0.05);
        _lab.Tap(LB);
        _lab.Tap(LB);
        _lab.Idle(0.5);
        Assert.Equal(["user:action/00ff"], ran);
        Assert.Empty(_lab.Log);
        _lab.Tap(LB);
        _lab.Idle(0.5);
        Assert.Equal(["PreviousTab"], _lab.Log);
        _lab.Hold(new PadState { Buttons = LB });
        _lab.Hold(new PadState { Buttons = LB | PadButtons.Left });
        Assert.Equal(new PixelRect(0, 0, 1000, 1000), _lab.Desktop.LastBounds);
        _lab.Idle(0.5);
        Assert.Single(ran);
        Assert.Single(_lab.Log);
    }
}
