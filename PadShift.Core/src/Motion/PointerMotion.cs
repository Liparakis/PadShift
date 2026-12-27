using System.Numerics;
using PadShift.Core.Settings;

namespace PadShift.Core.Motion;

/// <summary>Turns stick tilt into pointer velocity, in pixels per second.</summary>
public sealed class PointerMotion {
    // Tilt from which the extra speed builds up.
    private const float FullTilt = 0.95f;

    private Vector2 _velocity;
    private double _fullTiltSeconds;

    /// <param name="stick">Filtered stick position.</param>
    /// <param name="precision">0 for normal speed, 1 for full precision slowdown.</param>
    public Vector2 Update(Vector2 stick, double precision, double seconds, LabSettings settings) {
        var tilt = stick.Length();
        _fullTiltSeconds = tilt >= FullTilt ? _fullTiltSeconds + seconds : 0;
        var wanted = Vector2.Zero;
        if (tilt > 0) {
            var ramp = settings.PointerAccelerationSeconds <= 0
                ? (tilt >= FullTilt ? 1 : 0)
                : Math.Min(1, _fullTiltSeconds / settings.PointerAccelerationSeconds);
            var speed = settings.PointerSpeed * Math.Pow(tilt, settings.PointerCurve)
                                              * (1 + settings.PointerAccelerationBoost * ramp)
                                              * double.Lerp(1, settings.PrecisionFactor, precision);
            wanted = stick / tilt * (float) speed;
        }

        // Exponential smoothing gives the same feel at any update rate.
        var blend = settings.PointerSmoothingMs <= 0 ? 1 : 1 - Math.Exp(-seconds * 1000 / settings.PointerSmoothingMs);
        _velocity = Vector2.Lerp(_velocity, wanted, (float) blend);
        if (tilt == 0 && _velocity.LengthSquared() < 1) _velocity = Vector2.Zero;
        return _velocity;
    }

    public void Stop() {
        _velocity = Vector2.Zero;
        _fullTiltSeconds = 0;
    }
}
