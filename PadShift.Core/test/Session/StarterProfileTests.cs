using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Core.Tests.Fixtures;

namespace PadShift.Core.Tests.Session;

public class StarterProfileTests {
    private readonly SessionHarness _lab = new(StarterProfile.Abilities);
    private readonly List<LabCommand> _asked = [];

    public StarterProfileTests() {
        _lab.Lab.Settings = StarterProfile.Settings;
        _lab.Lab.CommandRequested += _asked.Add;
        _lab.Idle(0.1);
    }

    [Fact]
    public void AnAccidentalLeftStickPressDoesNothing() {
        var pointer = _lab.Desktop.PointerPosition;
        _lab.Tap(PadButtons.LeftStick);
        _lab.Idle(0.6);
        Assert.Empty(_lab.Log);
        Assert.Null(_lab.Lab.View.Notice);
        Assert.Equal(pointer, _lab.Desktop.PointerPosition);
    }

    [Fact]
    public void TheLeftStickTwiceSelectsTextAndHeldShowsTheDesktop() {
        _lab.Tap(PadButtons.LeftStick);
        _lab.Tap(PadButtons.LeftStick);
        _lab.Idle(0.4);
        _lab.Tap(PadButtons.Right);
        Assert.Equal(["SelectWordRight"], _lab.Log);
        _lab.Log.Clear();
        _lab.Hold(new PadState { Buttons = PadButtons.LeftStick }, 0.6);
        _lab.Idle(0.4);
        Assert.Equal(["ShowDesktop"], _lab.Log);
    }

    [Fact]
    public void ViewOpensTheWindowsAndHeldShowsPadShift() {
        _lab.Desktop.Others.Add(new OpenWindow(7, "One"));
        _lab.Tap(PadButtons.View);
        _lab.Idle(0.1);
        Assert.NotNull(_lab.Lab.View.Menu);
        _lab.Tap(PadButtons.B);
        _lab.Idle(0.3);
        _lab.Hold(new PadState { Buttons = PadButtons.View }, 0.6);
        _lab.Idle(0.4);
        Assert.Equal([LabCommand.ToggleApp], _asked);
        Assert.Null(_lab.Lab.View.Menu);
    }

    [Theory]
    [InlineData(PadButtons.View)]
    [InlineData(PadButtons.Menu)]
    [InlineData(PadButtons.View | PadButtons.Menu)]
    public void StoppingPadShiftDoesNothingElse(PadButtons first) {
        const PadButtons both = PadButtons.View | PadButtons.Menu;
        _lab.Hold(new PadState { Buttons = first }, 0.1);
        for (var i = 0; i < 28; i++) {
            _lab.Hold(new PadState { Buttons = both }, 0.05);
            Assert.Null(_lab.Lab.View.Menu);
        }

        Assert.Equal(SessionState.Stopped, _lab.Lab.View.State);
        _lab.Idle(0.6);
        Assert.Empty(_asked);
        Assert.Empty(_lab.Log);
    }

    [Fact]
    public void OnlyWhatTheUserChangedCountsAsChanged() {
        var starter = StarterProfile.Settings.Controls;
        Assert.All(
            PadControls.All,
            c => Assert.True(
                StarterProfile.IsUntouched(starter, c) && StarterProfile.IsUntouched(ControlMap.Default, c)
            )
        );
        Assert.False(
            StarterProfile.IsUntouched(
                starter.WithAction(PadControl.LeftStickClick, "padshift:mute"), PadControl.LeftStickClick
            )
        );
        Assert.False(
            StarterProfile.IsUntouched(
                starter.WithCombo(PadCombo.Of([PadControl.View, PadControl.X])!, "padshift:mute"), PadControl.View
            )
        );
        Assert.True(StarterProfile.IsUntouched(starter.WithAction(PadControl.Y, "padshift:mute"), PadControl.View));
    }

    [Fact]
    public void ItSurvivesASharecode() {
        var starter = new LabConfiguration("Mine", StarterProfile.Abilities, StarterProfile.Settings);
        Assert.Equal(starter.Settings, ShareCode.Read(ShareCode.Write(starter)).Settings);
    }
}
