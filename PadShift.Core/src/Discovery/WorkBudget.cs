namespace PadShift.Core.Discovery;

/// <summary>
///     Limits the time spent reading an app. A saved-up allowance covers a quick burst, such as the
///     first read of a window. Sustained work is held to a small share of time.
/// </summary>
/// <remarks>
///     The budget controls when the next call starts. It cannot shorten a call already sent to the app,
///     so a slow call leaves the allowance in debt and delays whatever follows.
/// </remarks>
public sealed class WorkBudget {
    private double _allowanceMs;
    private double _updated = double.NaN;

    public void Spend(double milliseconds) {
        _allowanceMs -= milliseconds;
    }

    /// <summary>Milliseconds to wait before the next call. Zero when work may continue.</summary>
    public double Delay(double now, double dutyPercent, double burstMs) {
        var rate = Math.Max(0.001, dutyPercent / 100);
        _allowanceMs = double.IsNaN(_updated)
            ? _allowanceMs + burstMs
            : Math.Min(burstMs, _allowanceMs + (now - _updated) * 1000 * rate);
        _updated = now;
        return _allowanceMs > 0 ? 0 : -_allowanceMs / rate;
    }
}
