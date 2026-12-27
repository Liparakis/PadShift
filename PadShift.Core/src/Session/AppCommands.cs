using PadShift.Core.Input;

namespace PadShift.Core.Session;

/// <summary>What the controller asks of PadShift's own window while that window is in front.</summary>
public enum AppCommand {
    Up,
    Down,
    Left,
    Right,
    Accept,
    Back,
    Reset,
    New,
    PreviousWidget,
    NextWidget,
    Controllers,
    Undo
}

/// <summary>Which role gives which command. The one place that decides it, also for button hints.</summary>
public static class AppCommands {
    // Sent the moment a button goes down.
    private static readonly (PadButtons Button, AppCommand Command)[] Buttons = [
        (PadButtons.A, AppCommand.Accept), (PadButtons.B, AppCommand.Back), (PadButtons.X, AppCommand.Reset),
        (PadButtons.Y, AppCommand.New), (PadButtons.RightBumper, AppCommand.NextWidget),
        (PadButtons.LeftStick, AppCommand.Undo)
    ];

    public static void Send(LayerArbiter input, Action<AppCommand>? send) {
        foreach (var (button, command) in Buttons) {
            if (input.Pressed(InputLayer.Base, button)) send?.Invoke(command);
        }

        if (input.LeftBumperTapped) send?.Invoke(AppCommand.PreviousWidget);
        if (input.Released(InputLayer.Base, PadButtons.Menu)) send?.Invoke(AppCommand.Controllers);
    }

    public static AppCommand Of(Direction direction) {
        return direction switch {
            Direction.Up => AppCommand.Up,
            Direction.Down => AppCommand.Down,
            Direction.Left => AppCommand.Left,
            _ => AppCommand.Right
        };
    }

    /// <summary>The role that gives a command.</summary>
    public static PadControl RoleOf(AppCommand command) {
        return command switch {
            AppCommand.Accept => PadControl.A,
            AppCommand.Back => PadControl.B,
            AppCommand.Reset => PadControl.X,
            AppCommand.New => PadControl.Y,
            AppCommand.PreviousWidget => PadControl.LeftBumper,
            AppCommand.NextWidget => PadControl.RightBumper,
            AppCommand.Controllers => PadControl.Menu,
            AppCommand.Undo => PadControl.LeftStick,
            _ => PadControl.DPad
        };
    }
}
