namespace PadShift.Core.Input;

/// <summary>
///     Turns the one press of a touchpad into a press of its left or right half, by where the finger is. A finger that
///     slides
///     on while it presses keeps the half it started on. Input thread only.
/// </summary>
public sealed class TouchpadButton {
    private PadControl? _held;

    /// <param name="finger">Where the finger is, from 0 on the left to 1 on the right, or null when that is not known.</param>
    public PadState Read(in PadState state, ControlMap map, float? finger) {
        if (!state.IsDown(PadControls.Touchpad)) {
            _held = null;
            return state;
        }

        _held ??= HasOwnJob(map) ? PadControls.Touchpad :
            finger >= 0.5f ? PadControls.TouchpadRight : PadControls.TouchpadLeft;
        return state with {
            Extras = (state.Extras & ~PadControls.BitOf(PadControls.Touchpad)) | PadControls.BitOf(_held.Value)
        };
    }

    // Profiles from before there were halves can use the touchpad as one button, and keep doing so.
    private static bool HasOwnJob(ControlMap map) {
        return map.RoleOf(PadControls.Touchpad) != PadControls.Touchpad || map.ActionOf(PadControls.Touchpad) is not
                                                                            null
                                                                        || map.Gestures.Any(g =>
                                                                            g.Gesture.Uses(PadControls.Touchpad)
                                                                        ) || map.Combos.Any(c =>
                                                                            c.Combo.Buttons.Contains(
                                                                                PadControls.Touchpad
                                                                            )
                                                                        );
    }
}
