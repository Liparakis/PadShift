namespace PadShift.Core.Input;

public enum GestureKind { Hold, DoubleTap, Together }

/// <summary>A way to press a button that runs an action besides what the button does when it is pressed once.</summary>
/// <param name="With">The other button of <see cref="GestureKind.Together"/>, otherwise null. It is the later one of the two, so a pair exists only once.</param>
public readonly record struct PadGesture(GestureKind Kind, PadControl Control, PadControl? With = null)
{
    // Saved in files, so these names must never change.
    private static readonly string[] Kinds = ["hold", "double", "together"];

    public static PadGesture Together(PadControl one, PadControl other) =>
        one < other ? new(GestureKind.Together, one, other) : new(GestureKind.Together, other, one);

    public bool Uses(PadControl control) => Control == control || With == control;

    /// <summary>The same gesture after some buttons got the place of others.</summary>
    public PadGesture Moved(Func<PadControl, PadControl> to) => With is { } with ? Together(to(Control), to(with)) : this with { Control = to(Control) };

    /// <summary>Such as "hold:x" or "together:a+b".</summary>
    public string Id => $"{Kinds[(int)Kind]}:{PadControls.IdOf(Control)}{(With is { } with ? "+" + PadControls.IdOf(with) : "")}";

    /// <summary>Reads an <see cref="Id"/>. Only its one spelling counts.</summary>
    public static PadGesture? Find(string id)
    {
        var parts = id.Split(':');
        if (parts.Length != 2 || Array.IndexOf(Kinds, parts[0]) is not (>= 0 and var kind)) return null;
        var names = parts[1].Split('+');
        if (names.Length > 2 || PadControls.Find(names[0]) is not { } control) return null;
        var gesture = new PadGesture((GestureKind)kind, control, names.Length == 2 ? PadControls.Find(names[1]) : null);
        return gesture.Id == id ? gesture : null;
    }
}

/// <summary>How long gestures take, in seconds.</summary>
/// <param name="Hold">Before a held button counts as held.</param>
/// <param name="DoubleTap">Between two taps, at most.</param>
/// <param name="Together">Between two buttons that count as pressed together, at most.</param>
public readonly record struct GestureTimes(double Hold, double DoubleTap, double Together);
