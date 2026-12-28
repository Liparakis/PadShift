using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Core.Settings;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Tests.Widgets;

public sealed class RoleTextsTests {
    [Fact]
    public void AButtonShowsEveryWayAlsoTheEmptyOnes() {
        Assert.Equal(
            [("Tap", "On-screen keyboard"), ("Hold", "Paste"), ("Double-tap", null), ("Combo", null)],
            Ways(PadControl.Y, ControlMap.Default)
        );
        Assert.Equal(
            [
                ("Click", "Go to the active window"), ("Hold click", "Show desktop"), ("Double-click", null),
                ("Combo", null)
            ], Ways(PadControl.LeftStickClick, ControlMap.Default)
        );
    }

    [Fact]
    public void WhatTheUserSetTakesThePlaceOfWhatItDid() {
        var copy = BuiltInActions.All.First(a => a.Name == "Copy").Id;
        var map = ControlMap.Default.WithGesture(new PadGesture(GestureKind.Hold, PadControl.LeftTrigger), copy)
                            .WithGesture(new PadGesture(GestureKind.DoubleTap, PadControl.LeftTrigger), copy);
        Assert.Equal(("Hold", "Copy"), Ways(PadControl.LeftTrigger, map)[1]);
        Assert.Equal(("Double-tap", "Copy"), Ways(PadControl.LeftTrigger, map)[2]);
        Assert.Equal(["Press", "Hold", "Double-tap", "Combo"], Ways(PadControl.LeftTrigger, ControlMap.Default).Select(w => w.When));
    }

    private static List<(string When, string? What)> Ways(PadControl control, ControlMap map) {
        var profile = new LabConfiguration("x", Abilities.Jumps, LabSettings.Default with { Controls = map });
        return [
            .. RoleTexts.Ways(control, profile, ControllerType.DualSense, id => BuiltInActions.Find(id)!.Name)
                        .Select(w => (w.When, w.What))
        ];
    }
}
