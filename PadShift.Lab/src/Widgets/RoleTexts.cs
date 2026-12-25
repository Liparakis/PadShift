using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Core.Settings;
using PadShift.Lab.Overlay;

namespace PadShift.Lab.Widgets;

/// <summary>Says in words what each role does. Must match <c>docs/CONTROLS.md</c>.</summary>
internal static class RoleTexts
{
    /// <summary>One short line, for choosing a role.</summary>
    public static string Name(PadControl role) => role switch
    {
        PadControl.A => "Click",
        PadControl.B => "Back",
        PadControl.X => "Right-click",
        PadControl.Y => "On-screen keyboard",
        PadControl.LeftBumper => "Previous tab, window controls",
        PadControl.RightBumper => "Next tab",
        PadControl.LeftTrigger => "Precise pointer",
        PadControl.RightTrigger => "Click and drag",
        PadControl.View => "Switch windows, movement menu",
        PadControl.Menu => "Start menu, quick menu",
        PadControl.LeftStick => "Move pointer",
        PadControl.RightStick => "Scroll",
        PadControl.LeftStickClick => "Go to the active window",
        PadControl.RightStickClick => "Middle click",
        _ when PadControls.IsExtra(role) => "Nothing yet",
        _ when PadControls.IsDirection(role) => $"{(PadControls.PadOf(role) switch
        {
            PadControl.LeftStick => "Move pointer",
            PadControl.RightStick => "Scroll",
            _ => "Jump",
        })} {PadControls.DirectionOf(role).ToString().ToLowerInvariant()}",
        _ => "Jump between targets",
    };

    /// <summary>What a control does in two or three words, for its label.</summary>
    public static string Short(PadControl control, ControlMap map) => EffectOf(control, map) switch
    {
        PadControl.Y => "Keyboard",
        PadControl.LeftBumper => "Previous tab",
        PadControl.LeftTrigger => "Slow",
        PadControl.RightTrigger => "Click, drag",
        PadControl.View => "Switch windows",
        PadControl.DPad => "Jump",
        PadControl.Menu => "Start menu",
        var role => Name(role),
    };

    /// <summary>What a control does. A direction does what its whole stick or D-pad does, that way.</summary>
    public static string Of(PadControl control, ControlMap map) => Name(EffectOf(control, map));

    private static PadControl EffectOf(PadControl control, ControlMap map) => PadControls.IsDirection(control)
        ? PadControls.FirstDirectionOf(map.RoleOf(PadControls.PadOf(control))) + (int)PadControls.DirectionOf(map.RoleOf(control))
        : map.JobOf(control);

    /// <summary>Everything a control does in a profile, as pairs of when and what.</summary>
    /// <param name="action">The name of the custom action it runs, if any. The layers keep their buttons.</param>
    public static IReadOnlyList<(string When, string What)> Describe(PadControl control, LabConfiguration profile, ControllerType type, string? action)
    {
        var usual = DescribeRole(control, profile, type);
        return action is null ? usual
            : [(usual is [{ When: "Tap" }, ..] ? "Tap" : "Press", action), .. usual.Where(d => d.When.StartsWith("With ", StringComparison.Ordinal) || d.When == "Hold" && d.What is not ("Drag" or "Slow the pointer"))];
    }

    /// <summary>The same with the gestures of the control, which matter more than what its layers do.</summary>
    /// <param name="nameOf">The name of an action, by its ID.</param>
    public static IReadOnlyList<(string When, string What)> Describe(PadControl control, LabConfiguration profile, ControllerType type, string? action, Func<string, string> nameOf)
    {
        const int most = 4;
        var usual = Describe(control, profile, type, action);
        if (control is PadControl.LeftStick or PadControl.RightStick)
        {
            // Moving it and clicking it are two things, and the click can have its own actions.
            var click = ControllerWidget.ClickOf(control);
            var own = profile.Settings.Controls.ActionOf(click) is { } id ? nameOf(id) : null;
            var clicks = Describe(click, profile, type, own, nameOf).Select(d => (d.When switch { "Tap" => "Click", "Hold" => "Hold click", _ => d.When }, d.What));
            return [.. usual.Take(1).Concat(clicks).Concat(usual.Skip(1)).Take(most)];
        }

        var gestures = profile.Settings.Controls.Gestures.Where(g => g.Gesture.Uses(control)).Select(g => (When: g.Gesture.Kind switch
        {
            GestureKind.Hold => "Hold",
            _ => "Double-tap",
        }, What: nameOf(g.Action)))
            .Concat(profile.Settings.Controls.Combos.Where(c => c.Combo.Starter == control).Select(c => (When: $"Then {string.Join(", ", c.Combo.Buttons.Skip(1).Select(b => ButtonNames.Of(b, type)))}", What: nameOf(c.Action)))).ToList();
        if (gestures.Count == 0) return usual;
        if (usual.Count == 0) usual = [("Press", action ?? Of(control, profile.Settings.Controls))];
        return [.. usual.Take(1).Concat(gestures).Concat(usual.Skip(1).Where(d => gestures.All(g => g.When != d.When))).Take(most)];
    }

    /// <summary>What a plain press does without an action of the user, and what that press is called.</summary>
    public static (string When, string What) Press(PadControl control, LabConfiguration profile, ControllerType type) =>
        DescribeRole(control, profile, type) is [var first, ..] && first.When != "Hold" ? first : ("Press", Of(control, profile.Settings.Controls));

    /// <summary>What holding a control does without a gesture, or null when that is the same as pressing it.</summary>
    public static string? Hold(PadControl control, LabConfiguration profile, ControllerType type) =>
        DescribeRole(control, profile, type).FirstOrDefault(d => d.When == "Hold").What;

    private static IReadOnlyList<(string When, string What)> DescribeRole(PadControl control, LabConfiguration profile, ControllerType type)
    {
        var (map, abilities) = (profile.Settings.Controls, profile.Abilities);
        var role = EffectOf(control, map);
        var window = $"With {ButtonNames.Of(map.ControlFor(PadControl.LeftBumper), type)} held";
        var hold = BuiltInActions.Find(map.UsualHoldOf(control))?.Name ?? "";
        return role switch
        {
            PadControl.A => [("Press", "Click"), ("Hold", "Drag")],
            PadControl.B => [("Tap", "Back"), ("Hold", "Escape"), (window, "Hold to close the window")],
            PadControl.X => [("Tap", "Right-click"), ("Hold", hold), (window, "Minimize")],
            PadControl.Y => [("Tap", "On-screen keyboard"), ("Hold", hold), (window, "Maximize or restore")],
            PadControl.LeftBumper => [("Tap", "Previous tab"), ("Hold", "Window controls")],
            PadControl.RightBumper => [("Tap", "Next tab"), ("Hold", hold)],
            PadControl.LeftTrigger => [("Hold", "Slow the pointer")],
            PadControl.RightTrigger => [("Pull", "Click"), ("Hold", "Drag")],
            PadControl.View => [("Tap", "Switch windows"), ("Hold", "Movement menu")],
            PadControl.Menu => [("Tap", "Start menu"), ("Hold", "Quick menu")],
            PadControl.LeftStick => [("Move", "Move the pointer"), (window, "Move it by its title bar. Push past an edge to snap.")],
            PadControl.LeftStickClick or PadControl.RightStickClick => [("Tap", Name(role)), ("Hold", hold)],
            // The name already says it all.
            >= PadControl.LeftStickUp => [],
            PadControl.RightStick => [("Move", "Scroll"), (window, "Pick an edge or corner, then resize")],
            _ =>
            [
                ("Press", abilities.HasFlag(Abilities.Jumps) ? "Jump between items" : "Arrow keys"),
                (window, "Snap to halves and quarters"),
            ],
        };
    }
}
