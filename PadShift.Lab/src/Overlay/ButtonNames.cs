using PadShift.Core.Input;

namespace PadShift.Lab.Overlay;

/// <summary>What people call a control on their own controller.</summary>
internal static class ButtonNames
{
    public static string Of(PadControl control, ControllerType type) => (control, type.Symbols) switch
    {
        (PadControl.LeftStick, _) => "Left stick",
        (PadControl.RightStick, _) => "Right stick",
        (PadControl.DPad, _) => "D-pad",
        (PadControl.LeftStickClick, _) => "Left stick click",
        (PadControl.RightStickClick, _) => "Right stick click",
        (PadControl.LeftPaddle1, _) => "Left paddle 1",
        (PadControl.RightPaddle1, _) => "Right paddle 1",
        (PadControl.LeftPaddle2, _) => "Left paddle 2",
        (PadControl.RightPaddle2, _) => "Right paddle 2",
        (PadControl.Extra1, _) => NameOfFirstExtra(type),
        _ when control == PadControls.TouchpadLeft => "Touchpad left",
        _ when control == PadControls.TouchpadRight => "Touchpad right",
        _ when control == PadControls.Touchpad => "Touchpad",
        ( > PadControl.Extra1, _) => $"Extra button {control - PadControl.Extra1 + 1}",
        _ when PadControls.IsDirection(control) => $"{Of(PadControls.PadOf(control), type)} {PadControls.DirectionOf(control).ToString().ToLowerInvariant()}",
        (PadControl.A, ButtonSymbols.PlayStation) => "Cross",
        (PadControl.B, ButtonSymbols.PlayStation) => "Circle",
        (PadControl.X, ButtonSymbols.PlayStation) => "Square",
        (PadControl.Y, ButtonSymbols.PlayStation) => "Triangle",
        (PadControl.View, _) => ViewAndMenu(type).View,
        (PadControl.Menu, _) => ViewAndMenu(type).Menu,
        _ => ButtonGlyphs.Text(control, type.Symbols) ?? control.ToString(),
    };

    public static string Of(PadGesture gesture, ControllerType type) => gesture.Kind switch
    {
        GestureKind.Hold => $"Hold {Of(gesture.Control, type)}",
        _ => $"Double-tap {Of(gesture.Control, type)}",
    };

    public static string Of(PadCombo combo, ControllerType type) => string.Join(" + ", combo.Buttons.Select(b => Of(b, type)));

    // The one button that most controllers have besides the usual ones.
    private static string NameOfFirstExtra(ControllerType type) =>
        type.Look == ControllerType.DualSense ? "Mute button" : type.Symbols switch { ButtonSymbols.Nintendo => "Capture button", ButtonSymbols.Xbox => "Share button", _ => "Extra button 1" };

    private static (string View, string Menu) ViewAndMenu(ControllerType type) =>
        type.Look == ControllerType.DualShock4 ? ("Share", "Options")
        : type.Look == ControllerType.Xbox360 ? ("Back", "Start")
        : type.Symbols switch
        {
            ButtonSymbols.PlayStation => ("Create", "Options"),
            ButtonSymbols.Nintendo => ("Minus", "Plus"),
            _ => ("View", "Menu"),
        };
}
