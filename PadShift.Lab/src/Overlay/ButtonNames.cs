using PadShift.Core.Input;

namespace PadShift.Lab.Overlay;

/// <summary>What people call a control on their own controller.</summary>
internal static class ButtonNames {
    public static string Of(PadControl control, ControllerType type) {
        return (control, type.Symbols) switch {
            (PadControl.LeftStick, _) => Texts.Of("button_names.left_stick"),
            (PadControl.RightStick, _) => Texts.Of("button_names.right_stick"),
            (PadControl.DPad, _) => Texts.Of("button_names.d_pad"),
            (PadControl.LeftStickClick, _) => Texts.Of("button_names.left_stick_click"),
            (PadControl.RightStickClick, _) => Texts.Of("button_names.right_stick_click"),
            (PadControl.LeftPaddle1, _) => Texts.Of("button_names.left_paddle_1"),
            (PadControl.RightPaddle1, _) => Texts.Of("button_names.right_paddle_1"),
            (PadControl.LeftPaddle2, _) => Texts.Of("button_names.left_paddle_2"),
            (PadControl.RightPaddle2, _) => Texts.Of("button_names.right_paddle_2"),
            (PadControl.Extra1, _) => NameOfFirstExtra(type),
            _ when control == PadControls.TouchpadLeft => Texts.Of("button_names.touchpad_left"),
            _ when control == PadControls.TouchpadRight => Texts.Of("button_names.touchpad_right"),
            _ when control == PadControls.Touchpad => Texts.Of("button_names.touchpad"),
            (> PadControl.Extra1, _) => Texts.Of("button_names.extra_button", control - PadControl.Extra1 + 1),
            _ when PadControls.IsDirection(control) => Texts.Of(
                "button.direction", Of(PadControls.PadOf(control), type), Way(control)
            ),
            (PadControl.A, ButtonSymbols.PlayStation) => Texts.Of("button_names.cross"),
            (PadControl.B, ButtonSymbols.PlayStation) => Texts.Of("button_names.circle"),
            (PadControl.X, ButtonSymbols.PlayStation) => Texts.Of("button_names.square"),
            (PadControl.Y, ButtonSymbols.PlayStation) => Texts.Of("button_names.triangle"),
            (PadControl.View, _) => ViewAndMenu(type).View,
            (PadControl.Menu, _) => ViewAndMenu(type).Menu,
            _ => ButtonGlyphs.Text(control, type.Symbols) ?? control.ToString()
        };
    }

    /// <summary>Which way a direction points, in one word.</summary>
    public static string Way(PadControl direction) {
        return Texts.Of("direction." + PadControls.DirectionOf(direction).ToString().ToLowerInvariant());
    }

    public static string Of(PadGesture gesture, ControllerType type) {
        return gesture.Kind switch {
            GestureKind.Hold => Texts.Of("button_names.hold", Of(gesture.Control, type)),
            _ => Texts.Of("button_names.double_tap", Of(gesture.Control, type))
        };
    }

    public static string Of(PadCombo combo, ControllerType type) {
        return string.Join(" + ", combo.Buttons.Select(b => Of(b, type)));
    }

    // The one button that most controllers have besides the usual ones.
    private static string NameOfFirstExtra(ControllerType type) {
        return type.Look == ControllerType.DualSense
            ? Texts.Of("button_names.mute_button")
            : type.Symbols switch {
                ButtonSymbols.Nintendo => Texts.Of("button_names.capture_button"),
                ButtonSymbols.Xbox => Texts.Of("button_names.share_button"),
                _ => Texts.Of("button_names.extra_button_1")
            };
    }

    private static (string View, string Menu) ViewAndMenu(ControllerType type) {
        return type.Look == ControllerType.DualShock4
            ? (Texts.Of("button_names.share"), Texts.Of("button_names.options"))
            : type.Look == ControllerType.Xbox360
                ? (Texts.Of("button_names.back"), Texts.Of("button_names.start"))
                : type.Symbols switch {
                    ButtonSymbols.PlayStation => (Texts.Of("button_names.create"), Texts.Of("button_names.options")),
                    ButtonSymbols.Nintendo => (Texts.Of("button_names.minus"), Texts.Of("button_names.plus")),
                    _ => (Texts.Of("button_names.view"), Texts.Of("button_names.menu"))
                };
    }
}
