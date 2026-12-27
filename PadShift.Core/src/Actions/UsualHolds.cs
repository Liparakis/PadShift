using PadShift.Core.Input;

namespace PadShift.Core.Actions;

/// <summary>What holding a button does until the user gives its hold another action.</summary>
/// <remarks>
///     Only easily undone actions, since a hold can happen by accident. Not in here: B, LB, View, and Menu, whose holds
///     are part of
///     the session, and A and the triggers, since holding them drags or slows. Profiles do not save these.
/// </remarks>
public static class UsualHolds {
    public static string? Of(PadControl role) {
        return role switch {
            PadControl.X => "padshift:copy",
            PadControl.Y => "padshift:paste",
            PadControl.RightBumper => "padshift:new_tab",
            PadControl.LeftStickClick => "padshift:show_desktop",
            PadControl.RightStickClick => "padshift:full_screen",
            _ => null
        };
    }
}
