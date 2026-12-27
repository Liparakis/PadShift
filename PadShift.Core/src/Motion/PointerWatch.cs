using System.Numerics;
using PadShift.Core.Session;

namespace PadShift.Core.Motion;

/// <summary>Notices when the pointer does not go where it is sent, since another program can refuse it. Input thread only.</summary>
internal sealed class PointerWatch(IDesktop desktop) {
    private const float Tolerance = 1.5f;
    private const double Patience = 0.4;
    private const double SilentFor = 15;

    private double? _since;
    private double _toldAt = double.NegativeInfinity;

    /// <returns>True when the user should be told now.</returns>
    public bool Check(Vector2 before, Vector2 wanted, Vector2 actual, double now) {
        if (Vector2.Distance(before, actual) > Tolerance) _since = null;

        // Against the edge of the screen it cannot move either.
        else if (Vector2.Distance(wanted, actual) > Tolerance && desktop.WorkAreaAt(wanted).Contains(wanted))
            _since ??= now;
        if (_since is not { } since || now - since < Patience) return false;
        _since = null;
        if (now - _toldAt < SilentFor) return false;
        _toldAt = now;
        return true;
    }
}
