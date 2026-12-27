namespace PadShift.Core.Input;

/// <summary>
///     Turns an analog trigger into a button. Separate press and release points stop a trigger
///     resting near the threshold from clicking repeatedly.
/// </summary>
public sealed class TriggerSwitch {
    public bool IsDown { get; private set; }

    public void Update(double value, double pressPoint, double releasePoint) {
        var release = Math.Min(releasePoint, pressPoint);
        IsDown = IsDown ? value > release : value >= pressPoint;
    }

    public void Reset() {
        IsDown = false;
    }
}
