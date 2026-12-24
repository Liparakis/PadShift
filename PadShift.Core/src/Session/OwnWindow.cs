using System.Numerics;

namespace PadShift.Core.Session;

/// <summary>
/// The one place that decides whether the buttons and D-pad belong to PadShift's own window. They do while
/// it is in front and the pointer is on it, so moving the pointer off it hands them to whatever is there.
/// </summary>
/// <remarks>Used only from the input thread, except <see cref="IsInFront"/>.</remarks>
internal sealed class OwnWindow
{
    // The window can come to the front with the pointer elsewhere. A bump of the desk must not take the controller away then.
    private const float Bump = 8;

    private volatile bool _isInFront;
    private bool _wasInFront;
    private bool _owns;
    private Vector2? _start;
    private Vector2 _pointer;

    /// <summary>Safe from any thread.</summary>
    public bool IsInFront
    {
        get => _isInFront;
        set => _isInFront = value;
    }

    /// <param name="isHolding">True during a drag or while a modifier is held. The owner never changes in the middle of one.</param>
    public bool Owns(bool isHolding, Vector2 pointer, IDesktop desktop)
    {
        var isInFront = _isInFront;
        if (isInFront != _wasInFront)
        {
            _wasInFront = _owns = isInFront;
            _start = _pointer = pointer;
            return _owns;
        }

        if (!isInFront || isHolding || pointer == _pointer) return _owns;
        if (_start is { } start && Vector2.Distance(start, pointer) < Bump) return _owns;
        _start = null;
        _pointer = pointer;
        return _owns = desktop.GetActiveWindow() is not { } window || window.Bounds.Contains(pointer);
    }
}
