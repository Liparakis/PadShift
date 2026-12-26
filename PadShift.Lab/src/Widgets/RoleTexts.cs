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
        PadControl.View => "Window wheel, movement menu",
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
        PadControl.View => "Window wheel",
        PadControl.DPad => "Jump",
        PadControl.Menu => "Start menu",
        var role => Name(role),
    };

    /// <summary>What a control does. A direction does what its whole stick or D-pad does, that way.</summary>
    public static string Of(PadControl control, ControlMap map) => Name(EffectOf(control, map));

    private static PadControl EffectOf(PadControl control, ControlMap map) => PadControls.IsDirection(control)
        ? PadControls.FirstDirectionOf(map.RoleOf(PadControls.PadOf(control))) + (int)PadControls.DirectionOf(map.RoleOf(control))
        : map.JobOf(control);

    /// <param name="When">How it is pressed.</param>
    /// <param name="What">What that does, or null for nothing yet.</param>
    /// <param name="Target">What <see cref="ActionDialog"/> starts with to change it, or <see cref="NewCombo"/>.</param>
    internal sealed record Way(string When, string? What, string Target);

    public const string NewCombo = "combo";

    /// <summary>Every way of pressing a button, also those that do nothing yet.</summary>
    /// <param name="nameOf">The name of an action, by its ID.</param>
    public static IReadOnlyList<Way> Ways(PadControl control, LabConfiguration profile, ControllerType type, Func<string, string> nameOf)
    {
        var map = profile.Settings.Controls;
        var isStick = control is PadControl.LeftStickClick or PadControl.RightStickClick;
        var (when, what) = Press(control, profile, type);
        List<Way> ways = [new(isStick ? "Click" : when, map.ActionOf(control) is { } own ? nameOf(own) : PadControls.IsExtra(control) && what == Name(control) ? null : what, "when:Press")];
        AddGesture(GestureKind.Hold, isStick ? "Hold click" : "Hold", Hold(control, profile, type));
        AddGesture(GestureKind.DoubleTap, isStick ? "Double-click" : "Double-tap", null);
        var combos = map.Combos.Where(c => c.Combo.Starter == control).ToList();
        ways.Add(combos.Count == 0 ? new("Combo", null, NewCombo) : new(combos.Count == 1 ? "Combo" : $"{combos.Count} combos", nameOf(combos[0].Action), "combo:" + combos[0].Combo.Id));
        return ways;

        void AddGesture(GestureKind kind, string name, string? usual)
        {
            // Slowing the pointer is all that this trigger does, so its press already says it.
            if (kind == GestureKind.Hold && map.JobOf(control) == PadControl.LeftTrigger && map.ActionOf(new PadGesture(kind, control)) is null) return;
            var isFree = map.Allows(control, kind);
            if (isFree || usual is not null) ways.Add(new(name, map.ActionOf(new PadGesture(kind, control)) is { } id ? nameOf(id) : string.IsNullOrEmpty(usual) ? null : usual, isFree ? "when:" + kind : "when:Press"));
        }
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
            PadControl.View => [("Tap", "Window wheel"), ("Hold", "Movement menu")],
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
