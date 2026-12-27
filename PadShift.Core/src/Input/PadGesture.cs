namespace PadShift.Core.Input;

public enum GestureKind {
    Hold,
    DoubleTap
}

/// <summary>A way to press a button that runs an action besides what the button does when it is pressed once.</summary>
public readonly record struct PadGesture(GestureKind Kind, PadControl Control) {
    // Saved in files, so these names must never change.
    private static readonly string[] Kinds = ["hold", "double"];

    /// <summary>Such as "hold:x".</summary>
    public string Id => $"{Kinds[(int) Kind]}:{PadControls.IdOf(Control)}";

    public bool Uses(PadControl control) {
        return Control == control;
    }

    /// <summary>The same gesture after some buttons got the place of others.</summary>
    public PadGesture Moved(Func<PadControl, PadControl> to) {
        return this with { Control = to(Control) };
    }

    /// <summary>Reads an <see cref="Id" />.</summary>
    public static PadGesture? Find(string id) {
        var parts = id.Split(':');
        return parts.Length == 2 && Array.IndexOf(Kinds, parts[0]) is >= 0 and var kind &&
               PadControls.Find(parts[1]) is { } control
            ? new PadGesture((GestureKind) kind, control)
            : null;
    }
}

/// <summary>How long gestures take, in seconds.</summary>
/// <param name="Hold">Before a held button counts as held.</param>
/// <param name="DoubleTap">Between two taps, at most.</param>
/// <param name="ComboPause">Before a combo runs that a longer one starts with.</param>
public readonly record struct GestureTimes(double Hold, double DoubleTap, double ComboPause);
