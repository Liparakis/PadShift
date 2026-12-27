using System.Numerics;

namespace PadShift.Core.Input;

public enum Direction {
    Up,
    Down,
    Left,
    Right
}

public static class Directions {
    public static Vector2 ToVector(this Direction direction) {
        return direction switch {
            Direction.Up => -Vector2.UnitY,
            Direction.Down => Vector2.UnitY,
            Direction.Left => -Vector2.UnitX,
            _ => Vector2.UnitX
        };
    }

    public static Direction Opposite(this Direction direction) {
        return direction switch {
            Direction.Up => Direction.Down,
            Direction.Down => Direction.Up,
            Direction.Left => Direction.Right,
            _ => Direction.Left
        };
    }

    public static Direction? FromButtons(PadButtons buttons) {
        return (buttons & PadButtons.DPad) switch {
            PadButtons.Up => Direction.Up,
            PadButtons.Down => Direction.Down,
            PadButtons.Left => Direction.Left,
            PadButtons.Right => Direction.Right,
            _ => null
        };
    }
}

public readonly record struct Repeat(Direction Direction, bool IsFirst);

/// <summary>Repeats a held D-pad direction after a delay, optionally getting faster.</summary>
public sealed class DirectionRepeater {
    private Direction? _held;
    private double _interval;
    private double _next;

    public Repeat? Update(
        PadButtons held,
        double now,
        double delay,
        double interval,
        double acceleration,
        double fastest
    ) {
        var direction = Directions.FromButtons(held);
        if (direction is null) {
            // A diagonal is ambiguous, so it pauses repeating instead of guessing.
            if ((held & PadButtons.DPad) == 0) _held = null;
            return null;
        }

        if (direction != _held) {
            _held = direction;
            _interval = interval;
            _next = now + delay;
            return new Repeat(direction.Value, true);
        }

        if (now < _next) return null;
        _next = now + _interval;
        _interval = Math.Max(fastest, _interval * acceleration);
        return new Repeat(direction.Value, false);
    }

    public void Reset() {
        _held = null;
    }
}
