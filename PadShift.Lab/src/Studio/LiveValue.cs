using PadShift.Core.Input;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Studio;

/// <summary>What a design can know about the controller right now.</summary>
/// <remarks>Read many times a second, so it allocates nothing.</remarks>
internal static class LiveValue {
    /// <summary>What a bar can show.</summary>
    public static IReadOnlyList<string> Names { get; } =
        ["Battery", "LeftTrigger", "RightTrigger", "LeftStickX", "LeftStickY", "RightStickX", "RightStickY"];

    /// <summary>The buttons that a piece can react to.</summary>
    public static IReadOnlyList<PadControl> Buttons { get; } = [
        PadControl.A, PadControl.B, PadControl.X, PadControl.Y, PadControl.DPadUp, PadControl.DPadDown,
        PadControl.DPadLeft, PadControl.DPadRight, PadControl.LeftBumper, PadControl.RightBumper,
        PadControl.LeftTrigger, PadControl.RightTrigger, PadControl.LeftStick, PadControl.RightStick, PadControl.View,
        PadControl.Menu
    ];

    public static bool IsKnown(string name) {
        return Names.Contains(name);
    }

    public static bool IsButton(string name) {
        return ButtonOf(name) is not null;
    }

    public static PadControl? ButtonOf(string? name) {
        // Not Enum.TryParse alone, which also takes numbers.
        return Enum.TryParse(name, out PadControl control) && Buttons.Contains(control) && control.ToString() == name
            ? control
            : null;
    }

    public static bool IsDown(PadControl button, in PadState reading) {
        return HomeScreen.IsDown(button, reading);
    }

    /// <summary>From 0 to 1. A stick at rest is in the middle.</summary>
    public static double Of(string name, in PadState reading, Battery? battery) {
        return Math.Clamp(
            name switch {
                "Battery" => (battery?.Percent ?? 0) / 100.0,
                "LeftTrigger" => reading.LeftTrigger,
                "RightTrigger" => reading.RightTrigger,
                "LeftStickX" => (reading.LeftStick.X + 1) / 2,
                "LeftStickY" => (reading.LeftStick.Y + 1) / 2,
                "RightStickX" => (reading.RightStick.X + 1) / 2,
                "RightStickY" => (reading.RightStick.Y + 1) / 2,
                _ => 0
            }, 0, 1
        );
    }
}
