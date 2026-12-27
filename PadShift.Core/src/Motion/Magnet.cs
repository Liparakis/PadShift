using System.Numerics;
using PadShift.Core.Scene;
using PadShift.Core.Settings;

namespace PadShift.Core.Motion;

/// <summary>
///     Draws the pointer onto a target, and on to the next one as soon as the stick pushes away from it. See
///     <see cref="Abilities" /> for what is on.
/// </summary>
public sealed class Magnet {
    // Longer targets, such as a text line, keep the pointer where it is along their length.
    private const int LongTarget = 240;

    // Pointer positions are whole pixels, so a step can end this far from where it was sent.
    private const float Rounding = 2;

    // How far from the middle of a target, as a share of the way to its edge, letting go still returns to it.
    private const float KeptShare = 0.4f;

    private const double SlowestShare = 0.1;
    private Vector2 _expected;
    private Vector2? _goal;
    private Target? _heldFor;

    private double _settleUntil;
    private bool _wasMoving;

    /// <param name="target">The target under the pointer, or the nearest one within the magnet radius.</param>
    /// <param name="next">The target the stick points to from there, if one is within the radius.</param>
    /// <param name="strength">How much this target should hold the pointer. 1 is usual.</param>
    public Vector2 Adjust(
        Abilities abilities,
        double strength,
        Vector2 velocity,
        Vector2 stick,
        Vector2 pointer,
        Target? target,
        Target? next,
        double now,
        double seconds,
        LabSettings settings
    ) {
        var tilt = stick.Length();
        var pull = (abilities & Abilities.Magnet) != 0 ? settings.MagnetPull * strength : 0;
        var slowdown = (abilities & Abilities.Slowdown) != 0
            ? Math.Clamp(1 - (1 - settings.MagnetSlowdown) * strength, SlowestShare, 1)
            : 1;
        var moving = tilt > 0;
        if (!moving) {
            if (_wasMoving && pull > 0 && (_heldFor ?? target) is { } rest) {
                (_goal, _expected) = (RestingPlace(rest, pointer), pointer);
                _settleUntil = now + settings.MagnetSettleMs / 1000;
            }

            _wasMoving = false;
            return Settle(velocity, pointer, now, Math.Max(seconds, 0.001));
        }

        (_goal, _wasMoving, _heldFor) = (null, true, null);
        if (target is null || tilt >= settings.MagnetEscape) return velocity;
        var isOn = target.Visible.Contains(pointer);
        var toCenter = target.Visible.Center - pointer;
        var pullSpeed = (float) (settings.PointerSpeed * pull * tilt);
        if (toCenter.Length() < Rounding || Vector2.Dot(toCenter, stick) <= 0) {
            // Never hold the pointer back. That would feel like it is stuck.
            if (!isOn || next is null || pull <= 0) return velocity;
            if (IsPastMiddle(target, pointer)) _heldFor = next;
            return velocity + Toward(next, pointer) * pullSpeed;
        }

        var away = Vector2.Distance(target.Visible.Clamp(pointer), pointer);
        var closeness = settings.MagnetRadius <= 0 ? 0 : Math.Clamp(1 - away / settings.MagnetRadius, 0, 1);

        // A magnet brings the pointer in quickly. Without one, slowing down has to begin on the way.
        var slowing = isOn ? 1 : pull > 0 ? 0 : closeness;
        return velocity * (float) double.Lerp(1, slowdown, slowing) +
               Vector2.Normalize(toCenter) * (float) (pullSpeed * closeness);
    }

    // The last step covers all that is left, so the pointer ends exactly on its goal.
    private Vector2 Settle(Vector2 velocity, Vector2 pointer, double now, double seconds) {
        // A jump or the mouse has taken the pointer elsewhere, so it must not be pulled back.
        if (Vector2.Distance(pointer, _expected) > Rounding) _goal = null;
        if (_goal is not { } goal) return velocity;
        var left = _settleUntil - now;
        if (left <= seconds) _goal = null;
        if (left < -seconds) return velocity;
        var glide = (goal - pointer) / (float) Math.Max(seconds, left);
        _expected = pointer + glide * (float) seconds;
        return glide;
    }

    private static bool IsPastMiddle(Target target, Vector2 pointer) {
        var box = target.Visible;
        var offset = Vector2.Abs(pointer - box.Center);
        return offset.X > box.Width * KeptShare / 2 || offset.Y > box.Height * KeptShare / 2;
    }

    private static Vector2 Toward(Target target, Vector2 pointer) {
        return Vector2.Normalize(RestingPlace(target, pointer) - pointer);
    }

    private static Vector2 RestingPlace(Target target, Vector2 pointer) {
        var (center, rest) = (target.Visible.Center, target.Visible.Clamp(pointer));
        return new Vector2(
            target.Visible.Width > LongTarget ? rest.X : center.X,
            target.Visible.Height > LongTarget ? rest.Y : center.Y
        );
    }
}
