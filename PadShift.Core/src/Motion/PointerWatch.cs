using System.Numerics;
using PadShift.Core.Session;

namespace PadShift.Core.Motion;

/// <summary>
///     Notices when the pointer does not go where it is sent, since another program can refuse it, and when another
///     program moves it with the same controller. Input thread only.
/// </summary>
/// <param name="echoed">Another program reads the controller too, see <see cref="EchoWatch" />.</param>
internal sealed class PointerWatch(IDesktop desktop, Action echoed) {
    private const float Tolerance = 1.5f;
    private const double Patience = 0.4;
    private const double SilentFor = 15;

    private readonly EchoWatch _echo = new();
    private double? _since;
    private double _toldAt = double.NegativeInfinity;

    /// <summary>Takes over where the pointer is now.</summary>
    /// <param name="scrolling">What the right stick itself does, whatever it was mapped to.</param>
    /// <param name="pointing">The stick that moves the pointer.</param>
    public Vector2 Follow(Vector2 before, Vector2 actual, Vector2 scrolling, Vector2 pointing, double now) {
        if (_echo.Check(actual - before, scrolling, pointing, now)) echoed();
        return actual;
    }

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
