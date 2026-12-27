using System.Numerics;

namespace PadShift.Core.Typing;

/// <summary>Points one stick at the keys of its half of the keyboard. Letting go returns to the home key, like a finger.</summary>
/// <remarks>The tilt says where to go, and a speed limit how fast. Without the limit a small push jumps over keys.</remarks>
internal sealed class HalfAim(bool isRight) {
    // The halves split where touch typing does: T is left, Y is right.
    private const int Split = 5;
    private const int HomeRow = 2;

    private const int LastRow = 3;

    // How far past the border of a key, in keys, before the next one is chosen.
    private const double Stickiness = 0.2;

    // Above 1, so the keys around the home key need less precision than the far ones.
    private const double Curve = 1.3;

    // The outermost keys are reached a little before the rim, since worn sticks do not get there.
    private const double FullTilt = 0.92;

    // Pulling a trigger shakes the stick, so the key is held from here until it is typed.
    private const double PullStart = 0.12;

    private readonly int _home = isRight ? 7 : 2;
    private double _column = isRight ? 7 : 2;
    private double _row = HomeRow;
    private bool _wasTyped;

    /// <summary>The key pointed at, in <see cref="KeyboardLayout.Rows" />.</summary>
    public (int Row, int Index) At { get; private set; } = (HomeRow, isRight ? 7 : 2);

    /// <param name="depth">How far this side's trigger is pulled.</param>
    /// <param name="isTyped">The trigger types in this update.</param>
    /// <param name="reach">How many keys it may move in this update.</param>
    public void Update(Vector2 stick, double depth, bool isTyped, double reach) {
        if (depth < PullStart) _wasTyped = false;
        else if (!_wasTyped) {
            _wasTyped = isTyped;
            return;
        }

        // A stick moves in a circle. Stretched to a square, the keys in the corners can be reached too.
        var longest = Math.Max(Math.Abs(stick.X), Math.Abs(stick.Y));
        var way = longest > 0 ? stick * (stick.Length() / longest) : stick;
        var (first, last) = isRight ? (Split, KeyboardLayout.Columns - 1) : (0, Split - 1);
        var row = Place(way.Y, 0, HomeRow, LastRow) - _row;
        var column = Place(way.X, first, _home, last) - _column;
        var part = Math.Min(1, reach / Math.Max(1e-9, Math.Sqrt(row * row + column * column)));
        _row += row * part;
        _column += column * part;
        At = (Nearest(_row, At.Row), Nearest(_column, At.Index));
    }

    private static double Place(double tilt, int first, int home, int last) {
        return home + Math.Sign(tilt) * Math.Pow(Math.Min(1, Math.Abs(tilt) / FullTilt), Curve) *
            (tilt < 0 ? home - first : last - home);
    }

    private static int Nearest(double place, int current) {
        return Math.Abs(place - current) < 0.5 + Stickiness ? current : (int) Math.Round(place);
    }
}
