using PadShift.Core.Actions;
using PadShift.Core.Geometry;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Core.Tests.Fixtures;

namespace PadShift.Core.Tests.Session;

public class BasicActionTests {
    private readonly SessionHarness _lab = new();

    // The same button by itself is the reference, so an action can never differ from it.
    [Theory]
    [InlineData(BuiltInActions.Click, PadButtons.A)]
    [InlineData(BuiltInActions.RightClick, PadButtons.X)]
    [InlineData(BuiltInActions.MiddleClick, PadButtons.RightStick)]
    [InlineData(BuiltInActions.Back, PadButtons.B)]
    [InlineData(BuiltInActions.NextTab, PadButtons.RightBumper)]
    [InlineData(BuiltInActions.PreviousTab, PadButtons.LeftBumper)]
    public void DoesTheSameAsTheButtonThatUsuallyDoesIt(string action, PadButtons button) {
        _lab.Tap(button);
        _lab.Idle(0.6);
        var usual = _lab.Log.ToList();
        Assert.NotEmpty(usual);
        _lab.Log.Clear();
        RunOnMenu(action);
        Assert.Equal(usual, _lab.Log);
    }

    [Theory]
    [InlineData(BuiltInActions.Minimize, "minimize")]
    [InlineData(BuiltInActions.CloseWindow, "close")]
    public void ChangesTheWindowInFront(string action, string expected) {
        _lab.Desktop.Window = new ActiveWindow(1, new PixelRect(0, 0, 800, 600), false);
        RunOnMenu(action);
        Assert.Equal([expected], _lab.Log);
    }

    [Fact]
    public void SaysSoWhenThereIsNoWindowToChange() {
        _lab.Desktop.Window = null;
        RunOnMenu(BuiltInActions.CloseWindow);
        Assert.Empty(_lab.Log);
        Assert.Equal(NoticeKind.Warning, _lab.Lab.View.Notice?.Kind);
    }

    [Fact]
    public void AClickDoesNotEndADrag() {
        Use(BuiltInActions.Click);
        _lab.Hold(new PadState { RightTrigger = 1 }, 0.1);
        var held = _lab.Log.ToList();
        _lab.Hold(new PadState { RightTrigger = 1, Buttons = PadButtons.Menu }, 0.05);
        _lab.Hold(new PadState { RightTrigger = 1 }, 0.3);
        Assert.Equal(held, _lab.Log);
    }

    private void RunOnMenu(string action) {
        Use(action);
        _lab.Tap(PadButtons.Menu);
        _lab.Idle(0.6);
    }

    // A changed profile ignores what is held, so nothing may be pressed in that moment.
    private void Use(string action) {
        _lab.Lab.Settings = LabSettings.Default with {
            Controls = ControlMap.Default.WithAction(PadControl.Menu, action)
        };
        _lab.Idle();
    }
}
