using System.Numerics;
using PadShift.Core.Input;

namespace PadShift.Core.Tests.Input;

public class ControlRemapperTests {
    private static PadState Apply(ControlMap map, PadState state) {
        return new ControlRemapper().Apply(state, map);
    }

    [Fact]
    public void EveryControlHasItsOwnIdAndButton() {
        var controls = PadControls.All;
        Assert.Equal(controls.Cast<PadControl?>(), controls.Select(c => PadControls.Find(PadControls.IdOf(c))));
        var buttons = controls.Select(PadControls.ButtonOf).Where(b => b != 0).ToList();
        Assert.Equal(14, buttons.Distinct().Count());
        Assert.Equal(14, buttons.Count);
        Assert.Equal(
            PadControls.MostExtras, controls.Where(PadControls.IsExtra).Select(PadControls.BitOf).Distinct().Count()
        );
        Assert.All(
            (string[]) ["extra_0", "extra_07", "extra_125", "extra_", "extra_-1", "extra_ 7"],
            id => Assert.Null(PadControls.Find(id))
        );
    }

    [Fact]
    public void ExtraButtonsDoNothingUntilTheyGetARole() {
        var held = new PadState {
            Extras = UInt128.MaxValue & ~PadControls.BitOf(PadControls.TouchpadLeft) &
                     ~PadControls.BitOf(PadControls.TouchpadRight)
        };
        Assert.Equal(default, Apply(ControlMap.Default, held));
        Assert.Equal(default, Apply(ControlMap.Default.Assign(PadControl.A, PadControl.B), held));
    }

    [Theory]
    [InlineData(PadControl.B, PadButtons.B)]
    [InlineData(PadControl.DPadLeft, PadButtons.Left)]
    [InlineData(PadControl.RightStickClick, PadButtons.RightStick)]
    public void ExtraButtonRepeatsARoleWithoutTakingIt(PadControl role, PadButtons expected) {
        var map = ControlMap.Default.Assign(PadControl.RightPaddle2, role);
        Assert.Equal(
            expected, Apply(map, new PadState { Extras = PadControls.BitOf(PadControl.RightPaddle2) }).Buttons
        );
        Assert.Equal(expected, Apply(map, new PadState { Buttons = expected }).Buttons);
        Assert.Equal(role, map.ControlFor(role));
    }

    [Fact]
    public void ExtraButtonCanPullATrigger() {
        var map = ControlMap.Default.Assign(PadControl.LeftPaddle1, PadControl.RightTrigger);
        Assert.Equal(
            new PadState { RightTrigger = 1 },
            Apply(map, new PadState { Extras = PadControls.BitOf(PadControl.LeftPaddle1), RightTrigger = 0.2f })
        );
    }

    [Fact]
    public void SwappedDirectionsInvertOneAxisOnly() {
        var map = ControlMap.Default.Assign(PadControl.RightStickUp, PadControl.RightStickDown)
                            .Assign(PadControl.DPadLeft, PadControl.DPadUp);
        var state = Apply(
            map,
            new PadState {
                LeftStick = new Vector2(0.2f, -0.4f), RightStick = new Vector2(0.3f, -0.8f),
                Buttons = PadButtons.Left | PadButtons.Down
            }
        );
        Assert.Equal(new Vector2(0.2f, -0.4f), state.LeftStick);
        Assert.Equal(new Vector2(0.3f, 0.8f), state.RightStick);
        Assert.Equal(PadButtons.Up | PadButtons.Down, state.Buttons);
    }

    [Fact]
    public void CustomControllersAreEqualByIdAndKeepOnlyExtraButtons() {
        var first = ControllerType.Custom(
            "ab12", "Scuf", ControllerType.Xbox, [PadControl.Extra1, PadControl.A, PadControl.LeftPaddle1]
        );
        var renamed = ControllerType.Custom("ab12", "Mine", first, first.Extras);
        Assert.Equal(first, renamed);
        Assert.Equal(ControllerType.Xbox, renamed.Look);
        Assert.Equal([PadControl.LeftPaddle1, PadControl.Extra1], renamed.Extras);
        Assert.Equal("ab12", renamed.Device);
        Assert.False(ControllerType.Xbox.IsCustom);
    }
}
