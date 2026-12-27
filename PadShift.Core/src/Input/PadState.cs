using System.Numerics;

namespace PadShift.Core.Input;

[Flags]
public enum PadButtons {
    None = 0,
    A = 1 << 0,
    B = 1 << 1,
    X = 1 << 2,
    Y = 1 << 3,
    LeftBumper = 1 << 4,
    RightBumper = 1 << 5,
    LeftStick = 1 << 6,
    RightStick = 1 << 7,
    View = 1 << 8,
    Menu = 1 << 9,
    Up = 1 << 10,
    Down = 1 << 11,
    Left = 1 << 12,
    Right = 1 << 13,
    DPad = Up | Down | Left | Right
}

/// <summary>One normalized controller reading. Sticks are -1 to 1 with Y pointing down, like the screen.</summary>
public readonly record struct PadState(
    PadButtons Buttons,
    Vector2 LeftStick,
    Vector2 RightStick,
    float LeftTrigger,
    float RightTrigger
) {
    /// <summary>The extra buttons that are down, one bit each. See <see cref="PadControls.BitOf" />.</summary>
    public UInt128 Extras { get; init; }

    /// <summary>How far the finger on the touchpad moved since the last reading. The touchpad is 1 wide, with Y pointing down.</summary>
    public Vector2 Touch { get; init; }

    /// <summary>How fast the controller is turned to the right and down, in radians a second.</summary>
    public Vector2 Turn { get; init; }

    /// <summary>Whether a button is down. False for a stick, its directions, and a trigger.</summary>
    public bool IsDown(PadControl control) {
        return PadControls.IsExtra(control)
            ? (Extras & PadControls.BitOf(control)) != 0
            : (Buttons & PadControls.ButtonOf(control)) != 0;
    }
}
