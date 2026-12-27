using System.Numerics;

namespace PadShift.Core.Input;

/// <summary>Divides the tilt of a stick into eight directions, numbered clockwise from the top.</summary>
public static class EightWays {
    public const int Count = 8;

    private const double Degrees = 360.0 / Count;

    // Past the border between two directions by this much before it changes, so it cannot flicker there.
    private const double BorderDegrees = 6;

    /// <param name="current">The direction chosen so far, which is kept a little longer.</param>
    public static int Of(Vector2 tilt, int? current) {
        var degrees = Math.Atan2(tilt.X, -tilt.Y) * 180 / Math.PI;
        if (current is { } way &&
            Math.Abs(Math.IEEERemainder(degrees - way * Degrees, 360)) < Degrees / 2 + BorderDegrees) return way;
        return ((int) Math.Round(degrees / Degrees) + Count) % Count;
    }
}
