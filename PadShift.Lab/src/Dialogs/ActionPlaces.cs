using PadShift.Core.Actions;
using PadShift.Core.Input;

namespace PadShift.Lab.Dialogs;

/// <summary>Which action is the same as what a button does by itself.</summary>
internal static class ActionPlaces {
    /// <summary>
    ///     The action that does the same as pressing a button in this role. A click cannot drag, but nothing else comes
    ///     closer.
    /// </summary>
    public static string? UsualPress(PadControl role) {
        return role switch {
            PadControl.A or PadControl.RightTrigger => BuiltInActions.Click,
            PadControl.B => BuiltInActions.Back,
            PadControl.X => BuiltInActions.RightClick,
            PadControl.Y => BuiltInActions.Keyboard,
            PadControl.LeftBumper => BuiltInActions.PreviousTab,
            PadControl.RightBumper => BuiltInActions.NextTab,
            PadControl.View => BuiltInActions.OpenWindows,
            PadControl.Menu => BuiltInActions.StartMenu,
            PadControl.RightStickClick => BuiltInActions.MiddleClick,
            _ => null
        };
    }

    public static string? UsualHold(PadControl control, ControlMap map) {
        return map.JobOf(control) switch {
            PadControl.B => BuiltInActions.Escape,
            PadControl.View => BuiltInActions.MovementMenu,
            PadControl.Menu => BuiltInActions.QuickMenu,
            _ => map.UsualHoldOf(control)
        };
    }
}
