using PadShift.Core.Actions;
using PadShift.Core.Input;

namespace PadShift.Core.Settings;

/// <summary>What a new profile starts with, and what a reset goes back to. Approved by the owner on 2026-12-27.</summary>
/// <remarks>
/// Apart from <see cref="LabSettings.Default"/>, which share codes rely on and which therefore must not change.
/// This can change, since a code and a file hold what is different here.
/// </remarks>
public static class StarterProfile {
    public static LabSettings Settings { get; } = LabSettings.Default with {
        Controls = ControlMap.Default
                             // Easily pressed by accident while moving the pointer.
                             .WithAction(PadControl.LeftStickClick, BuiltInActions.Nothing)
                             .WithGesture(
                                 new PadGesture(GestureKind.DoubleTap, PadControl.LeftStickClick),
                                 BuiltInActions.SelectText
                             )
                             .WithGesture(new PadGesture(GestureKind.Hold, PadControl.View), BuiltInActions.ToggleApp),
    };

    /// <summary>Whether a control runs only what PadShift came with, now or before there was a starter profile.</summary>
    public static bool IsUntouched(ControlMap map, PadControl control) => map.RunsTheSame(control, Settings.Controls) ||
                                                                          map.RunsTheSame(control, ControlMap.Default);

    public static Abilities Abilities => Abilities.Magnet | Abilities.Slowdown | Abilities.Jumps;
}
