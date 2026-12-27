using System.Numerics;
using PadShift.Core.Input;
using PadShift.Core.Settings;

namespace PadShift.Core.Motion;

/// <summary>
///     Moves the pointer with a finger on the touchpad, and by turning the controller while LT is held. Pure
///     functions.
/// </summary>
public static class HandMotion {
    // For a finger that goes all the way across, at a speed of 1.
    private const float PixelsAcross = 1100;

    private const float PixelsPerRadian = 900;

    // Hands are never still and sensors drift. Below this it is no movement.
    private const float StillRadiansPerSecond = 0.03f;
    private const float AimDepth = 0.5f;

    /// <param name="reading">With the buttons as the controller has them.</param>
    /// <param name="precision">How far the trigger with the role of LT is pulled.</param>
    /// <returns>Pixels to move now.</returns>
    public static Vector2 Step(in PadState reading, float precision, double seconds, LabSettings settings) {
        var step = reading.Touch * PixelsAcross * (float) settings.TouchpadSpeed;
        if (settings.GyroSpeed > 0 && precision >= AimDepth && reading.Turn.Length() is var turn &&
            turn > StillRadiansPerSecond) {
            // The still part is taken off, so slow aiming starts smoothly.
            step += reading.Turn / turn * (turn - StillRadiansPerSecond) * PixelsPerRadian *
                    (float) (settings.GyroSpeed * seconds);
        }

        return step;
    }
}
