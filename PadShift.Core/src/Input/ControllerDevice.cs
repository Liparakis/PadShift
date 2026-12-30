namespace PadShift.Core.Input;

/// <summary>What a controller can do besides buttons and sticks.</summary>
[Flags]
public enum ControllerFeatures {
    None = 0,

    /// <summary>It feels where a finger is.</summary>
    Touchpad = 1,

    /// <summary>It feels how it is turned.</summary>
    Gyro = 2,

    /// <summary>Its triggers can push back.</summary>
    TriggerResistance = 4,

    /// <summary>Its triggers have motors, or can act like it.</summary>
    TriggerVibration = 8
}

/// <param name="Percent">0 to 100.</param>
public sealed record Battery(int Percent, bool IsCharging);

/// <summary>One connected controller, as the platform sees it.</summary>
/// <param name="Key">Recognizes this controller again. Lowercase hex digits that reveal no serial number.</param>
/// <param name="Name">What the controller calls itself.</param>
/// <param name="Kind">The built-in type it behaves like.</param>
/// <param name="Extras">The extra buttons it reports on their own.</param>
public sealed record ControllerDevice(string Key, string Name, ControllerType Kind, IReadOnlyList<PadControl> Extras) {
    public ControllerFeatures Features { get; init; }

    /// <summary>Null when it does not say.</summary>
    public bool? IsWireless { get; init; }
}
