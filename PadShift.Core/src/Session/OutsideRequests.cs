using PadShift.Core.Input;

namespace PadShift.Core.Session;

/// <summary>For actions that are carried out elsewhere and take a while, or last as long as a button is held.</summary>
/// <remarks><see cref="IsHeld" /> and <see cref="Post" /> are safe from any thread. The rest is for the input thread.</remarks>
public sealed class OutsideRequests {
    private const float Pulled = 0.3f;
    private (PadButtons Buttons, UInt128 Extras, bool Left, bool Right) _asked;
    private volatile bool _isHeld;
    private PadState _latest;
    private Action? _posted, _taken;

    /// <summary>
    ///     Whether the buttons that were down when the last action started all still are. These are the real ones, whatever
    ///     they were
    ///     remapped to. False from the start when nothing was held, as after a tap.
    /// </summary>
    public bool IsHeld => _isHeld;

    /// <summary>
    ///     Does something on the input thread with the next update, or never when PadShift is not acting then. Only the
    ///     last one counts.
    /// </summary>
    public void Post(Action work) {
        Interlocked.Exchange(ref _posted, work);
    }

    internal void Start() {
        _asked = (_latest.Buttons, _latest.Extras, _latest.LeftTrigger > Pulled, _latest.RightTrigger > Pulled);
        _isHeld = _asked != default;
    }

    internal void Update(in PadState pad) {
        _latest = pad;
        _taken = Interlocked.Exchange(ref _posted, null);
        if (_isHeld) {
            _isHeld = (pad.Buttons & _asked.Buttons) == _asked.Buttons &&
                      (pad.Extras & _asked.Extras) == _asked.Extras &&
                      (!_asked.Left || pad.LeftTrigger > Pulled) && (!_asked.Right || pad.RightTrigger > Pulled);
        }
    }

    /// <summary>Only what was posted before this update, since <see cref="Update" /> forgets what was not done.</summary>
    internal void DoPosted() {
        _taken?.Invoke();
    }
}
