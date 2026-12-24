using PadShift.Core.Input;
using PadShift.Core.Settings;

namespace PadShift.Core.Session;

/// <summary>Requests from the controller that the app shell carries out.</summary>
public enum LabCommand { PreviousConfiguration, NextConfiguration, ToggleDeveloperView, ToggleApp, MarkMoment, Calibrate }

/// <summary>What the buttons do while View is held.</summary>
public static class LabCommands
{
    private static readonly (PadButtons Button, LabCommand Command)[] Buttons =
    [
        (PadButtons.RightBumper, LabCommand.NextConfiguration), (PadButtons.LeftBumper, LabCommand.PreviousConfiguration),
        (PadButtons.Y, LabCommand.ToggleDeveloperView), (PadButtons.X, LabCommand.ToggleApp), (PadButtons.A, LabCommand.MarkMoment),
        (PadButtons.Left, LabCommand.Calibrate),
    ];

    /// <summary>The ability to turn on or off, if one was chosen.</summary>
    public static Abilities AbilityChosen(LayerArbiter input) =>
        input.Pressed(InputLayer.Lab, PadButtons.Up) ? Abilities.Magnet :
        input.Pressed(InputLayer.Lab, PadButtons.Right) ? Abilities.Slowdown :
        input.Pressed(InputLayer.Lab, PadButtons.Down) ? Abilities.Jumps : Abilities.None;

    public static void Send(LayerArbiter input, Action<LabCommand>? send)
    {
        foreach (var (button, command) in Buttons)
        {
            if (input.Pressed(InputLayer.Lab, button)) send?.Invoke(command);
        }
    }
}
