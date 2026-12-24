using System.Numerics;

namespace PadShift.Core.Typing;

/// <summary>Points one stick at the keys of its half of the keyboard. Letting go returns to the home key, like a finger.</summary>
internal sealed class HalfAim(bool isRight)
{
    // The halves split where touch typing does: T is left, Y is right.
    private const int Split = 5;
    private const int HomeRow = 2;
    private const int LastRow = 3;
    // How far past the border of a key, in keys, before the next one is chosen.
    private const double Stickiness = 0.15;
    // Pulling a trigger shakes the stick, so the key is held from here until it is typed.
    private const double PullStart = 0.12;

    private readonly int _home = isRight ? 7 : 2;
    private bool _wasTyped;

    /// <summary>The key pointed at, in <see cref="KeyboardLayout.Rows"/>.</summary>
    public (int Row, int Index) At { get; private set; } = (HomeRow, isRight ? 7 : 2);

    /// <param name="depth">How far this side's trigger is pulled.</param>
    /// <param name="isTyped">The trigger types in this update.</param>
    public void Update(Vector2 stick, double depth, bool isTyped)
    {
        if (depth < PullStart) _wasTyped = false;
        else if (!_wasTyped)
        {
            _wasTyped = isTyped;
            return;
        }

        // A stick moves in a circle. Stretched to a square, the keys in the corners can be reached too.
        var longest = Math.Max(Math.Abs(stick.X), Math.Abs(stick.Y));
        var way = longest > 0 ? stick * (stick.Length() / longest) : stick;
        var (first, last) = isRight ? (Split, KeyboardLayout.Columns - 1) : (0, Split - 1);
        At = (Along(way.Y, 0, HomeRow, LastRow, At.Row), Along(way.X, first, _home, last, At.Index));
    }

    private static int Along(double tilt, int first, int home, int last, int current)
    {
        var place = home + Math.Clamp(tilt, -1, 1) * (tilt < 0 ? home - first : last - home);
        return Math.Abs(place - current) < 0.5 + Stickiness ? current : (int)Math.Round(place);
    }
}
