using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Core.Tests.Fixtures;

namespace PadShift.Core.Tests.Actions;

public class CustomActionTests {
    private const string Mine = "user:action/00ff";

    private static (SessionHarness Lab, List<string> Ran) Start(ControlMap map, Abilities abilities = Abilities.Jumps) {
        var lab = new SessionHarness(abilities);
        var ran = new List<string>();
        lab.Lab.ActionRequested += ran.Add;
        lab.Lab.Settings = LabSettings.Default with { Controls = map };
        lab.Idle(0.05);
        return (lab, ran);
    }

    [Theory]
    [InlineData(PadControl.A, 0.6)]
    [InlineData(PadControl.B, 0.1)]
    [InlineData(PadControl.RightBumper, 0.1)]
    [InlineData(PadControl.LeftBumper, 0.1)]
    [InlineData(PadControl.View, 0.1)]
    [InlineData(PadControl.Menu, 0.1)]
    [InlineData(PadControl.RightStickClick, 0.1)]
    [InlineData(PadControl.DPadUp, 0.6)]
    public void AButtonRunsItsActionOnceInsteadOfItsRole(PadControl control, double seconds) {
        var (lab, ran) = Start(ControlMap.Default.WithAction(control, Mine));
        lab.Hold(new PadState { Buttons = PadControls.ButtonOf(control) }, seconds);
        lab.Idle(0.1);
        Assert.Equal([Mine], ran);
        Assert.Empty(lab.Log);
    }

    [Theory]
    [InlineData(PadControl.B, "Escape")]
    [InlineData(PadControl.RightBumper, "NewTab")]
    [InlineData(PadControl.LeftBumper)]
    [InlineData(PadControl.View)]
    [InlineData(PadControl.Menu)]
    public void HoldingAButtonThatDoesSomethingElseThenNeverRunsTheActionOfItsTap(
        PadControl control,
        string held = ""
    ) {
        var (lab, ran) = Start(ControlMap.Default.WithAction(control, Mine));
        lab.Hold(new PadState { Buttons = PadControls.ButtonOf(control) }, 1);
        lab.Idle(0.5);
        Assert.Empty(ran);
        Assert.Equal(held, string.Join(",", lab.Log));
        Assert.Equal(control is PadControl.View or PadControl.Menu, lab.Lab.View.Menu is not null);
    }

    [Fact]
    public void ATriggerRunsItsActionOnceAndNeverClicks() {
        var (lab, ran) = Start(ControlMap.Default.WithAction(PadControl.RightTrigger, Mine));
        foreach (var pull in new[] { 0.2f, 0.48f, 0.9f, 0.45f, 0.6f, 0.2f })
            lab.Hold(new PadState { RightTrigger = pull }, 0.05);
        lab.Idle(0.1);
        Assert.Equal([Mine], ran);
        Assert.Empty(lab.Log);
    }

    [Fact]
    public void TheLastPossibleExtraButtonWorks() {
        var last = PadControls.All[^1];
        var (lab, ran) = Start(ControlMap.Default.WithAction(last, Mine).Assign(PadControls.Extra(40), PadControl.B));
        lab.Hold(new PadState { Extras = PadControls.BitOf(last) }, 0.05);
        lab.Hold(new PadState { Extras = PadControls.BitOf(PadControls.Extra(40)) }, 0.05);
        lab.Idle(0.05);
        Assert.Equal([Mine], ran);
        Assert.Equal(["Back down", "Back up"], lab.Log);
    }

    [Fact]
    public void LayersKeepTheirButtonsAndNothingRunsHalfway() {
        var (lab, ran) = Start(ControlMap.Default.WithAction(PadControl.Y, Mine));
        lab.Hold(new PadState { Buttons = PadButtons.LeftBumper }, 0.05);
        lab.Hold(new PadState { Buttons = PadButtons.LeftBumper | PadButtons.Y }, 0.05);
        lab.Hold(new PadState { Buttons = PadButtons.Y }, 0.2);
        lab.Idle(0.05);
        Assert.Empty(ran);
        Assert.Equal(["maximize"], lab.Log);
    }

    [Fact]
    public void NothingRunsWhileStoppedOrInPadShiftsOwnWindow() {
        var (lab, ran) = Start(
            ControlMap.Default.WithAction(PadControl.A, Mine).WithAction(PadControl.LeftPaddle1, Mine)
        );
        var press = new PadState { Buttons = PadButtons.A, Extras = PadControls.BitOf(PadControl.LeftPaddle1) };
        var commands = new List<AppCommand>();
        lab.Lab.AppCommandRequested += commands.Add;
        lab.Lab.IsAppInFront = true;
        lab.Idle(0.05);
        lab.Hold(press, 0.05);
        Assert.Equal([AppCommand.Accept], commands);
        lab.Lab.IsAppInFront = false;
        lab.Hold(press, 0.1);
        lab.Idle(0.05);
        lab.Lab.ToggleStopped();
        lab.Idle(0.05);
        lab.Hold(press, 0.05);
        lab.Lab.ToggleStopped();
        lab.Hold(press, 0.05);
        Assert.Empty(ran);
    }

    [Fact]
    public void SwappingButtonsTakesTheActionAlongAndRemovingItBringsTheRoleBack() {
        var map = ControlMap.Default.WithAction(PadControl.A, Mine).Assign(PadControl.B, PadControl.A);
        Assert.Equal((null, Mine), (map.ActionOf(PadControl.A), map.ActionOf(PadControl.B)));
        Assert.Equal(PadControl.B, map.RoleOf(PadControl.A));
        Assert.Equal(PadControl.A, map.WithAction(PadControl.B, null).RoleOf(PadControl.B));
        Assert.NotEqual(map, map.WithAction(PadControl.B, null));
        Assert.Throws<ArgumentException>(() => map.WithAction(PadControl.LeftStick, Mine));
    }

    [Fact]
    public void ProfilesAndCodesKeepOnlyTheIdOfAnAction() {
        var map = ControlMap.Default.WithAction(PadControl.A, CustomAction.NewId())
                            .Assign(PadControls.Extra(100), PadControl.A);
        var profile = new LabConfiguration("x", Abilities.Jumps, LabSettings.Default with { Controls = map });
        Assert.Equal(map, ConfigurationFormat.Read(ConfigurationFormat.Write(profile)).Settings.Controls);
        Assert.Equal(map, ShareCode.Read(ShareCode.Write(profile)).Settings.Controls);
        Assert.Contains("\"version\": 4", ConfigurationFormat.Write(profile));
        Assert.Contains("\"version\": 3", ConfigurationFormat.Write(profile with { Settings = LabSettings.Default }));
    }

    [Theory]
    [InlineData("a", "calc.exe")]
    [InlineData("a", "user:action/../../x")]
    [InlineData("a", "user:action/")]
    [InlineData("left_stick", Mine)]
    [InlineData("extra_9999", Mine)]
    public void AProfileCannotNameAnythingButAnAction(string control, string action) {
        Assert.Throws<ConfigurationFormatException>(() =>
            ConfigurationFormat.Read(
                $$$"""{"version":4,"abilities":"hybrid","actions":{"{{{control}}}":"{{{action}}}"}}"""
            )
        );
    }
}
