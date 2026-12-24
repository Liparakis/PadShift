using System.Numerics;
using PadShift.Core.Settings;

namespace PadShift.Core.Motion;

/// <summary>
/// Holds the pointer still for a moment while the trigger is pulled, since pulling it can nudge the
/// stick. A clear stick movement overrides the hold. A hold time of zero turns this off.
/// </summary>
public sealed class ClickStabilizer
{
    // Trigger travel that signals a pull has begun, before the click point is reached.
    private const double PullStart = 0.06;

    private bool _pulling;
    private bool _wasDown;
    private double _holdUntil;
    private Vector2 _stickAtStart;

    /// <summary>Returns true while pointer movement should be ignored.</summary>
    public bool Update(double trigger, bool isDown, Vector2 stick, double now, LabSettings settings)
    {
        var pulling = trigger >= PullStart;
        if ((pulling && !_pulling) || (isDown && !_wasDown))
        {
            if (!_pulling) _stickAtStart = stick;
            _holdUntil = now + settings.ClickHoldMs / 1000;
        }

        _pulling = pulling;
        _wasDown = isDown;
        if (settings.ClickHoldMs <= 0 || now >= _holdUntil) return false;

        // Already moving on purpose, or moved clearly since the pull began.
        if (_stickAtStart.Length() < settings.ClickHoldBreakout &&
            Vector2.Distance(stick, _stickAtStart) < settings.ClickHoldBreakout) return true;
        _holdUntil = now;
        return false;
    }
}
