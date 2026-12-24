using System.Numerics;

namespace PadShift.Core.Input;

public static class StickFilter
{
    /// <summary>Radial deadzone. Rescales so movement starts from zero at the inner edge.</summary>
    public static Vector2 Apply(Vector2 raw, double inner, double outer)
    {
        var length = raw.Length();
        if (length <= inner || length == 0) return Vector2.Zero;
        var scaled = Math.Min(1, (length - inner) / Math.Max(0.01, outer - inner));
        return raw / length * (float)scaled;
    }
}
