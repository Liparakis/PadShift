namespace PadShift.Core.Input;

/// <summary>What belongs together among the controls, and their stable names.</summary>
public static class PadControls {
    private const string ExtraPrefix = "extra_";

    /// <summary>As many as Windows reports for one device.</summary>
    public const int MostExtras = 128;

    // In the order of PadControl. A stick as a whole and a trigger have no button.
    private static readonly PadButtons[] Buttons = [
        PadButtons.A, PadButtons.B, PadButtons.X, PadButtons.Y, PadButtons.LeftBumper, PadButtons.RightBumper, 0, 0,
        PadButtons.View, PadButtons.Menu, 0, 0, 0,
        0, 0, 0, 0, 0, 0, 0, 0, PadButtons.Up, PadButtons.Down, PadButtons.Left, PadButtons.Right,
        PadButtons.LeftStick, PadButtons.RightStick
    ];

    // Saved in files, so these names must never change.
    private static readonly string[] Ids = [
        "a", "b", "x", "y", "left_bumper", "right_bumper", "left_trigger", "right_trigger", "view", "menu",
        "left_stick", "right_stick", "d_pad",
        "left_stick_up", "left_stick_down", "left_stick_left", "left_stick_right",
        "right_stick_up", "right_stick_down", "right_stick_left", "right_stick_right",
        "d_pad_up", "d_pad_down", "d_pad_left", "d_pad_right", "left_stick_click", "right_stick_click",
        "left_paddle_1", "right_paddle_1", "left_paddle_2", "right_paddle_2"
    ];

    /// <summary>Every control, including all extra buttons that could exist.</summary>
    public static IReadOnlyList<PadControl> All { get; } =
        [.. Enumerable.Range(0, (int) PadControl.LeftPaddle1 + MostExtras).Select(i => (PadControl) i)];

    /// <summary>
    ///     The click of a whole touchpad. It and its halves are the last extra buttons, since the numbers before them
    ///     belong to the buttons of the device.
    /// </summary>
    public static PadControl Touchpad => All[^1];

    /// <summary>A click on the right half of a touchpad, see <see cref="TouchpadButton" />.</summary>
    public static PadControl TouchpadRight => All[^2];

    public static PadControl TouchpadLeft => All[^3];

    /// <summary>The extra button with this number, from 1. The four paddles have names of their own.</summary>
    public static PadControl Extra(int number) {
        return PadControl.Extra1 + number - 1 is var extra && number > 0 && (int) extra < All.Count
            ? extra
            : throw new ArgumentOutOfRangeException(nameof(number));
    }

    public static bool IsTouchpadHalf(PadControl control) {
        return control == TouchpadLeft || control == TouchpadRight;
    }

    /// <summary>The place of an extra button in <see cref="PadState.Extras" />.</summary>
    public static UInt128 BitOf(PadControl extra) {
        return UInt128.One << (extra - PadControl.LeftPaddle1);
    }

    /// <summary>
    ///     Paddles and other buttons that most controllers do not have. They do nothing until they get a role, except for
    ///     the halves of a touchpad.
    /// </summary>
    public static bool IsExtra(PadControl control) {
        return control >= PadControl.LeftPaddle1;
    }

    /// <summary>The click of a stick, or the control itself.</summary>
    public static PadControl ClickOf(PadControl control) {
        return control switch {
            PadControl.LeftStick => PadControl.LeftStickClick,
            PadControl.RightStick => PadControl.RightStickClick,
            _ => control
        };
    }

    /// <summary>Where a control is on a controller. A stick click is on its stick.</summary>
    public static PadControl PlaceOf(PadControl control) {
        return control switch {
            PadControl.LeftStickClick => PadControl.LeftStick,
            PadControl.RightStickClick => PadControl.RightStick,
            _ => control
        };
    }

    public static bool IsDirection(PadControl control) {
        return control is >= PadControl.LeftStickUp and <= PadControl.DPadRight;
    }

    /// <summary>
    ///     The button of a control, or none for a stick, its directions, the D-pad as a whole, a trigger, and an extra
    ///     button.
    /// </summary>
    public static PadButtons ButtonOf(PadControl control) {
        return IsExtra(control) ? PadButtons.None : Buttons[(int) control];
    }

    /// <summary>The first direction of a stick or the D-pad. The others follow it in the order of <see cref="Direction" />.</summary>
    public static PadControl FirstDirectionOf(PadControl pad) {
        return pad switch {
            PadControl.LeftStick => PadControl.LeftStickUp,
            PadControl.RightStick => PadControl.RightStickUp,
            PadControl.DPad => PadControl.DPadUp,
            _ => throw new ArgumentOutOfRangeException(nameof(pad), pad, "This control has no directions.")
        };
    }

    /// <summary>The stick or D-pad that a direction belongs to.</summary>
    public static PadControl PadOf(PadControl direction) {
        return direction <= PadControl.LeftStickRight ? PadControl.LeftStick :
            direction <= PadControl.RightStickRight ? PadControl.RightStick : PadControl.DPad;
    }

    public static Direction DirectionOf(PadControl direction) {
        return (Direction) (direction - FirstDirectionOf(PadOf(direction)));
    }

    public static string IdOf(PadControl control) {
        return (int) control < Ids.Length
            ? Ids[(int) control]
            : ExtraPrefix + (control - PadControl.Extra1 + 1);
    }

    public static PadControl? Find(string? id) {
        if (Array.IndexOf(Ids, id) is >= 0 and var index) return (PadControl) index;
        if (id?.StartsWith(ExtraPrefix, StringComparison.Ordinal) != true ||
            !int.TryParse(id.AsSpan(ExtraPrefix.Length), out var number)) return null;
        if (number < 1 || (int) PadControl.Extra1 + number > All.Count) return null;

        // Only one spelling, so "extra_07" is not another name for "extra_7".
        return IdOf(Extra(number)) == id ? Extra(number) : null;
    }
}
