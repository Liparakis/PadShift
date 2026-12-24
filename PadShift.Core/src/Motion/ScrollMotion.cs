using System.Numerics;
using PadShift.Core.Settings;

namespace PadShift.Core.Motion;

/// <summary>Turns stick tilt into scroll steps of 1/120 notch, keeping fractions for smooth slow scrolling.</summary>
public sealed class ScrollMotion
{
    private const float UnitsPerNotch = 120;
    private Vector2 _remainder;

    public (int Horizontal, int Vertical) Update(Vector2 stick, double seconds, LabSettings settings)
    {
        var tilt = stick.Length();
        if (tilt == 0)
        {
            _remainder = Vector2.Zero;
            return default;
        }

        var speed = settings.ScrollSpeed * Math.Pow(tilt, settings.ScrollCurve) * UnitsPerNotch;
        _remainder += stick / tilt * (float)(speed * seconds);
        var (x, y) = ((int)_remainder.X, (int)_remainder.Y);
        _remainder -= new Vector2(x, y);
        return (x, y);
    }
}
