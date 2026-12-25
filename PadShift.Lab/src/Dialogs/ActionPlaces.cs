using PadShift.Core.Actions;
using PadShift.Core.Input;

namespace PadShift.Lab.Dialogs;

/// <summary>Which buttons already do an action, whether by themselves or because the user chose it.</summary>
internal static class ActionPlaces
{
    public static ILookup<string, PadControl> Find(ControlMap map, IEnumerable<PadControl> buttons) =>
        buttons.Where(ControlMap.CanRun).SelectMany(b => Of(map, b).Select(a => (Action: a, Button: b))).Distinct().ToLookup(p => p.Action, p => p.Button);

    /// <summary>The action that does the same as pressing a button in this role. A click cannot drag, but nothing else comes closer.</summary>
    public static string? UsualPress(PadControl role) => role switch
    {
        PadControl.A or PadControl.RightTrigger => BuiltInActions.Click,
        PadControl.B => BuiltInActions.Back,
        PadControl.X => BuiltInActions.RightClick,
        PadControl.Y => BuiltInActions.Keyboard,
        PadControl.LeftBumper => BuiltInActions.PreviousTab,
        PadControl.RightBumper => BuiltInActions.NextTab,
        PadControl.View => BuiltInActions.SwitchWindows,
        PadControl.Menu => BuiltInActions.StartMenu,
        PadControl.RightStickClick => BuiltInActions.MiddleClick,
        _ => null,
    };

    public static string? UsualHold(PadControl control, ControlMap map) => map.JobOf(control) switch
    {
        PadControl.B => BuiltInActions.Escape,
        PadControl.View => BuiltInActions.MovementMenu,
        PadControl.Menu => BuiltInActions.QuickMenu,
        _ => map.UsualHoldOf(control),
    };

    private static IEnumerable<string> Of(ControlMap map, PadControl button)
    {
        var own = map.Gestures.Where(g => g.Gesture.Uses(button)).ToList();
        var hold = own.Any(g => g.Gesture.Kind == GestureKind.Hold) ? null : UsualHold(button, map);
        return own.Select(g => g.Action).Concat(map.Combos.Where(c => c.Combo.Starter == button).Select(c => c.Action)).Append(map.ActionOf(button) ?? UsualPress(map.JobOf(button))).Append(hold).OfType<string>();
    }
}
