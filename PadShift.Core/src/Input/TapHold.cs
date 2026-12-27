namespace PadShift.Core.Input;

public enum TapHoldResult {
    None,
    Tap,
    Hold
}

/// <summary>Separates a tap from a hold. The hold fires once at the threshold, the tap on release.</summary>
public sealed class TapHold {
    private double _since = double.NaN;

    public double Progress(double now, double seconds) {
        return double.IsNaN(_since) ? 0 : Math.Clamp((now - _since) / Math.Max(0.001, seconds), 0, 1);
    }

    public TapHoldResult Update(bool pressed, bool held, double now, double seconds) {
        if (pressed) _since = now;
        if (double.IsNaN(_since)) return TapHoldResult.None;
        if (!held) {
            _since = double.NaN;
            return TapHoldResult.Tap;
        }

        if (now - _since < seconds) return TapHoldResult.None;
        _since = double.NaN;
        return TapHoldResult.Hold;
    }

    public void Cancel() {
        _since = double.NaN;
    }
}
