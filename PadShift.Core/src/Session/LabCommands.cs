using PadShift.Core.Actions;
using PadShift.Core.Settings;

namespace PadShift.Core.Session;

/// <summary>Requests from the controller that the app shell carries out.</summary>
public enum LabCommand {
    PreviousConfiguration,
    NextConfiguration,
    ToggleDeveloperView,
    ToggleApp,
    MarkMoment,
    Calibrate,
    ResetControls,

    /// <summary>Another program reads the controller too, so everything happens twice.</summary>
    ExplainClash
}

/// <summary>The actions that change PadShift itself, and the wheel they lie on.</summary>
public static class LabCommands {
    /// <summary>The wheel that holding View opens. The abilities lie up, right, and down.</summary>
    public static QuickMenuLayout Movement { get; } = QuickMenuLayout.From(
        [
            BuiltInActions.Magnet, BuiltInActions.NextProfile, BuiltInActions.Slowdown, BuiltInActions.ToggleApp,
            BuiltInActions.Jumps, BuiltInActions.DeveloperView, BuiltInActions.Calibrate,
            BuiltInActions.PreviousProfile
        ]
    )!;

    /// <summary>The ability an action turns on or off, or none.</summary>
    public static Abilities AbilityOf(string action) {
        return action switch {
            BuiltInActions.Magnet => Abilities.Magnet,
            BuiltInActions.Slowdown => Abilities.Slowdown,
            BuiltInActions.Jumps => Abilities.Jumps,
            _ => Abilities.None
        };
    }

    /// <summary>Says whether the ability of this action is on now.</summary>
    internal static string AbilityText(string action, bool isOn) {
        return Texts.Of(isOn ? "session.ability_on" : "session.ability_off", BuiltInActions.Find(action)!.Name);
    }

    public static LabCommand? Of(string action) {
        return action switch {
            BuiltInActions.PreviousProfile => LabCommand.PreviousConfiguration,
            BuiltInActions.NextProfile => LabCommand.NextConfiguration,
            BuiltInActions.DeveloperView => LabCommand.ToggleDeveloperView,
            BuiltInActions.ToggleApp => LabCommand.ToggleApp,
            BuiltInActions.MarkMoment => LabCommand.MarkMoment,
            BuiltInActions.Calibrate => LabCommand.Calibrate,
            _ => null
        };
    }
}
