using System.Numerics;

namespace PadShift.Core.Motion;

/// <summary>
///     Notices that another program turns the same controller into a mouse, as Steam's desktop layout does. Every press
///     then counts twice. Input thread only.
/// </summary>
/// <remarks>
///     PadShift never moves the pointer with the stick that scrolls. When the pointer follows that stick in two clearly
///     different directions, someone else is reading it. One direction alone could be a hand on the mouse. So this
///     needs no look at other programs or their files, and finds any program that does it.
/// </remarks>
internal sealed class EchoWatch {
    private const float Pushed = 0.5f, AtRest = 0.2f, FarEnough = 60, SameWay = 0.5f;
    private const double SilentFor = 600;
    private float _along, _aside;
    private Vector2? _first;
    private double _toldAt = double.NegativeInfinity;

    /// <param name="moved">How far the pointer went without PadShift since the last update.</param>
    /// <param name="scrolling">The stick that scrolls.</param>
    /// <param name="pointing">The stick that moves the pointer.</param>
    /// <returns>True when the user should be told now.</returns>
    public bool Check(Vector2 moved, Vector2 scrolling, Vector2 pointing, double now) {
        if (scrolling.Length() < Pushed || pointing.Length() > AtRest) {
            _along = _aside = 0;
            return false;
        }

        var way = Vector2.Normalize(scrolling);
        var along = Vector2.Dot(moved, way);
        var aside = (moved - way * along).Length();
        if (along > aside) _along += along;
        else _aside += moved.Length();
        if (_along < FarEnough || _aside > _along / 4) return false;
        _first ??= way;
        if (Vector2.Dot(_first.Value, way) > SameWay) return false;
        _first = null;
        _along = _aside = 0;
        if (now - _toldAt < SilentFor) return false;
        _toldAt = now;
        return true;
    }
}
