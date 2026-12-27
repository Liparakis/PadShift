using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Core.Settings;
using PadShift.Lab.Overlay;

namespace PadShift.Lab.Widgets;

/// <summary>Says in words what each role does. Must match <c>docs/CONTROLS.md</c>.</summary>
internal static class RoleTexts {
    public const string NewCombo = "combo";

    /// <summary>One short line, for choosing a role.</summary>
    public static string Name(PadControl role) {
        return role switch {
            PadControl.A => Texts.Of("role.click"),
            PadControl.B => Texts.Of("role.back"),
            PadControl.X => Texts.Of("role.right_click"),
            PadControl.Y => Texts.Of("role.on_screen_keyboard"),
            PadControl.LeftBumper => Texts.Of("role.previous_tab_window_controls"),
            PadControl.RightBumper => Texts.Of("role.next_tab"),
            PadControl.LeftTrigger => Texts.Of("role.precise_pointer"),
            PadControl.RightTrigger => Texts.Of("role.click_and_drag"),
            PadControl.View => Texts.Of("role.window_wheel_movement_menu"),
            PadControl.Menu => Texts.Of("role.start_menu_quick_menu"),
            PadControl.LeftStick => Texts.Of("role.move_pointer"),
            PadControl.RightStick => Texts.Of("role.scroll"),
            PadControl.LeftStickClick => Texts.Of("role.go_to_the_active_window"),
            PadControl.RightStickClick => Texts.Of("role.middle_click"),
            _ when PadControls.IsExtra(role) => Texts.Of("role.nothing_yet"),
            _ when PadControls.IsDirection(role) => Texts.Of(
                "button.direction", PadControls.PadOf(role) switch {
                    PadControl.LeftStick => Texts.Of("role.move_pointer"),
                    PadControl.RightStick => Texts.Of("role.scroll"),
                    _ => Texts.Of("role.jump")
                }, ButtonNames.Way(role)
            ),
            _ => Texts.Of("role.jump_between_targets")
        };
    }

    /// <summary>What a control does in two or three words, for its label.</summary>
    public static string Short(PadControl control, ControlMap map) {
        return EffectOf(control, map) switch {
            PadControl.Y => Texts.Of("role.keyboard"),
            PadControl.LeftBumper => Texts.Of("role.previous_tab"),
            PadControl.LeftTrigger => Texts.Of("role.slow"),
            PadControl.RightTrigger => Texts.Of("role.click_drag"),
            PadControl.View => Texts.Of("role.window_wheel"),
            PadControl.DPad => Texts.Of("role.jump"),
            PadControl.Menu => Texts.Of("role.start_menu"),
            var role => Name(role)
        };
    }

    /// <summary>What a control does. A direction does what its whole stick or D-pad does, that way.</summary>
    public static string Of(PadControl control, ControlMap map) {
        return Name(EffectOf(control, map));
    }

    private static PadControl EffectOf(PadControl control, ControlMap map) {
        return PadControls.IsDirection(control)
            ? PadControls.FirstDirectionOf(map.RoleOf(PadControls.PadOf(control))) +
              (int) PadControls.DirectionOf(map.RoleOf(control))
            : map.JobOf(control);
    }

    /// <summary>Every way of pressing a button, also those that do nothing yet.</summary>
    /// <param name="nameOf">The name of an action, by its ID.</param>
    public static IReadOnlyList<Way> Ways(
        PadControl control,
        LabConfiguration profile,
        ControllerType type,
        Func<string, string> nameOf
    ) {
        var map = profile.Settings.Controls;
        var isStick = control is PadControl.LeftStickClick or PadControl.RightStickClick;
        var (when, what) = Press(control, profile, type);
        List<Way> ways = [
            new(
                isStick ? Texts.Of("role.click") : when,
                map.ActionOf(control) is { } own ? nameOf(own) :
                PadControls.IsExtra(control) && what == Name(control) ? null : what, "when:Press"
            )
        ];
        AddGesture(
            GestureKind.Hold, isStick ? Texts.Of("role.hold_click") : Texts.Of("common.hold"),
            Hold(control, profile, type)
        );
        AddGesture(GestureKind.DoubleTap, isStick ? Texts.Of("role.double_click") : Texts.Of("role.double_tap"), null);
        var combos = map.Combos.Where(c => c.Combo.Starter == control).ToList();
        ways.Add(
            combos.Count == 0
                ? new Way(Texts.Of("role.combo"), null, NewCombo)
                : new Way(
                    combos.Count == 1 ? Texts.Of("role.combo") : Texts.Of("role.combos", combos.Count),
                    nameOf(combos[0].Action), "combo:" + combos[0].Combo.Id
                )
        );
        return ways;

        void AddGesture(GestureKind kind, string name, string? usual) {
            // Slowing the pointer is all that this trigger does, so its press already says it.
            if (kind == GestureKind.Hold && map.JobOf(control) == PadControl.LeftTrigger &&
                map.ActionOf(new PadGesture(kind, control)) is null) return;
            var isFree = map.Allows(control, kind);
            if (isFree || usual is not null) {
                ways.Add(
                    new Way(
                        name,
                        map.ActionOf(new PadGesture(kind, control)) is { } id ? nameOf(id) :
                        string.IsNullOrEmpty(usual) ? null : usual, isFree ? "when:" + kind : "when:Press"
                    )
                );
            }
        }
    }

    /// <summary>What a plain press does without an action of the user, and what that press is called.</summary>
    public static (string When, string What) Press(PadControl control, LabConfiguration profile, ControllerType type) {
        return DescribeRole(control, profile, type) is [var first, ..] && first.When != Texts.Of("common.hold")
            ? first
            : (Texts.Of("role.press"), Of(control, profile.Settings.Controls));
    }

    /// <summary>What holding a control does without a gesture, or null when that is the same as pressing it.</summary>
    public static string? Hold(PadControl control, LabConfiguration profile, ControllerType type) {
        return DescribeRole(control, profile, type).FirstOrDefault(d => d.When == Texts.Of("common.hold")).What;
    }

    private static IReadOnlyList<(string When, string What)> DescribeRole(
        PadControl control,
        LabConfiguration profile,
        ControllerType type
    ) {
        var (map, abilities) = (profile.Settings.Controls, profile.Abilities);
        var role = EffectOf(control, map);
        var window = Texts.Of("role.with_held", ButtonNames.Of(map.ControlFor(PadControl.LeftBumper), type));
        var hold = BuiltInActions.Find(map.UsualHoldOf(control))?.Name ?? "";
        return role switch {
            PadControl.A =>
                [(Texts.Of("role.press"), Texts.Of("role.click")), (Texts.Of("common.hold"), Texts.Of("role.drag"))],
            PadControl.B => [
                (Texts.Of("role.tap"), Texts.Of("role.back")), (Texts.Of("common.hold"), Texts.Of("role.escape")),
                (window, Texts.Of("role.hold_to_close_the_window"))
            ],
            PadControl.X => [
                (Texts.Of("role.tap"), Texts.Of("role.right_click")), (Texts.Of("common.hold"), hold),
                (window, Texts.Of("role.minimize"))
            ],
            PadControl.Y => [
                (Texts.Of("role.tap"), Texts.Of("role.on_screen_keyboard")), (Texts.Of("common.hold"), hold),
                (window, Texts.Of("role.maximize_or_restore"))
            ],
            PadControl.LeftBumper => [
                (Texts.Of("role.tap"), Texts.Of("role.previous_tab")),
                (Texts.Of("common.hold"), Texts.Of("role.window_controls"))
            ],
            PadControl.RightBumper =>
                [(Texts.Of("role.tap"), Texts.Of("role.next_tab")), (Texts.Of("common.hold"), hold)],
            PadControl.LeftTrigger => [(Texts.Of("common.hold"), Texts.Of("role.slow_the_pointer"))],
            PadControl.RightTrigger =>
                [(Texts.Of("role.pull"), Texts.Of("role.click")), (Texts.Of("common.hold"), Texts.Of("role.drag"))],
            PadControl.View => [
                (Texts.Of("role.tap"), Texts.Of("role.window_wheel")),
                (Texts.Of("common.hold"), Texts.Of("role.movement_menu"))
            ],
            PadControl.Menu => [
                (Texts.Of("role.tap"), Texts.Of("role.start_menu")),
                (Texts.Of("common.hold"), Texts.Of("common.quick_menu"))
            ],
            PadControl.LeftStick => [
                (Texts.Of("role.move"), Texts.Of("role.move_the_pointer")),
                (window, Texts.Of("role.move_it_by_its_title"))
            ],
            PadControl.LeftStickClick or PadControl.RightStickClick =>
                [(Texts.Of("role.tap"), Name(role)), (Texts.Of("common.hold"), hold)],
            // The name already says it all.
            >= PadControl.LeftStickUp => [],
            PadControl.RightStick =>
                [(Texts.Of("role.move"), Texts.Of("role.scroll")), (window, Texts.Of("role.pick_an_edge_or_corner"))],
            _ => [
                (Texts.Of("role.press"),
                    abilities.HasFlag(Abilities.Jumps)
                        ? Texts.Of("role.jump_between_items")
                        : Texts.Of("role.arrow_keys")),
                (window, Texts.Of("role.snap_to_halves_and_quarters"))
            ]
        };
    }

    /// <param name="When">How it is pressed.</param>
    /// <param name="What">What that does, or null for nothing yet.</param>
    /// <param name="Target">What <see cref="Dialogs.ActionDialog" /> starts with to change it, or <see cref="NewCombo" />.</param>
    internal sealed record Way(string When, string? What, string Target);
}
