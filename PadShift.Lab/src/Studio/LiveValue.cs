using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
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
        PadControl.Menu, PadControls.TouchpadLeft, PadControls.TouchpadRight
    ];

    public static bool IsKnown(string name) {
        return Names.Contains(name);
    }

    /// <summary>Stands for the button that is selected on the page, in the place of the name of one.</summary>
    public const string Chosen = "Selected";

    /// <summary>What can be so or not, for a look that a piece only has meanwhile.</summary>
    public static IReadOnlyList<string> States { get; } = [
        "Magnet", "Slowdown", "Jumps", "Connected", "Paused", "Carrying", "Narrow", "Short"
    ];

    /// <summary>Before a state, for when it is not so.</summary>
    public const char Not = '!';

    /// <summary>Whether this is one of <see cref="States" />, or the opposite of one.</summary>
    public static bool IsState(string state) {
        return States.Contains(state.StartsWith(Not) ? state[1..] : state);
    }

    /// <summary>What happens to a piece itself.</summary>
    public const string Pressed = "Pressed", Appeared = "Appeared";

    /// <summary>What a piece can react to: something about itself, or a state that begins.</summary>
    public static IReadOnlyList<string> Events { get; } = [
        Pressed, Chosen, Appeared, .. States, .. States.Select(s => Not + s)
    ];

    public static bool IsEvent(string name) {
        return Events.Contains(name);
    }

    /// <param name="state">See <see cref="IsState" />.</param>
    public static bool IsSo(string? state, AppWindow app) {
        if (state?.StartsWith(Not) == true) return !IsSo(state[1..], app);
        return state switch {
            "Magnet" => app.Library.Current.Abilities.HasFlag(Abilities.Magnet),
            "Slowdown" => app.Library.Current.Abilities.HasFlag(Abilities.Slowdown),
            "Jumps" => app.Library.Current.Abilities.HasFlag(Abilities.Jumps),
            "Connected" => app.Library.Shown == app.Library.Connected &&
                           app.Session.View.State != SessionState.NoController,
            "Paused" => app.Session.View.State == SessionState.Stopped,
            "Carrying" => app.Desk.Home.IsCarrying,
            _ => Adapting.IsSo(state, app.Room.Room) == true
        };
    }

    public static PadControl? ButtonOf(string? name) {
        if (name is null) return null;
        foreach (var button in Buttons)
            if (NameOf(button) == name) return button;
        return null;
    }

    /// <summary>The name of a button in the file of a design. It must never change.</summary>
    public static string NameOf(PadControl button) {
        return button == PadControls.TouchpadLeft ? "TouchpadLeft"
            : button == PadControls.TouchpadRight ? "TouchpadRight" : button.ToString();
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
