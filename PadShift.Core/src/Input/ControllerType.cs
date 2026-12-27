namespace PadShift.Core.Input;

/// <summary>What is printed on the buttons. Only for drawing and naming them.</summary>
public enum ButtonSymbols {
    Xbox,
    PlayStation,
    Nintendo
}

/// <summary>A kind of controller, or one that the user set up. Each has its own profiles.</summary>
/// <param name="Id">Stable. Saved profiles belong to it, so it must never change.</param>
/// <remarks>Never a source of behavior. The session treats all controllers alike. Two are equal when their IDs are.</remarks>
public sealed record ControllerType(string Id, string Name, ButtonSymbols Symbols) {
    private const string CustomPrefix = "user:controller/custom_";

    public static readonly ControllerType DualSense = new(
        "padshift:controller/dualsense", "DualSense", ButtonSymbols.PlayStation
    );

    public static readonly ControllerType DualShock4 = new(
        "padshift:controller/dualshock_4", "DualShock 4", ButtonSymbols.PlayStation
    );

    public static readonly ControllerType Xbox = new("padshift:controller/xbox", "Xbox Controller", ButtonSymbols.Xbox);

    public static readonly ControllerType Xbox360 = new(
        "padshift:controller/xbox_360", "Xbox 360 Controller", ButtonSymbols.Xbox
    );

    public static readonly ControllerType SwitchPro = new(
        "padshift:controller/switch_pro", "Switch Pro Controller", ButtonSymbols.Nintendo
    );

    public static readonly ControllerType JoyCons = new(
        "padshift:controller/joy_cons", "Joy-Con pair", ButtonSymbols.Nintendo
    );

    public static IReadOnlyList<ControllerType> All { get; } =
        [DualSense, DualShock4, Xbox, Xbox360, SwitchPro, JoyCons];

    /// <summary>The built-in type whose picture and button names it uses. Itself for a built-in type.</summary>
    public ControllerType Look {
        get => field ?? this;
        private init;
    }

    /// <summary>The extra buttons of a controller that the user set up.</summary>
    public IReadOnlyList<PadControl> Extras { get; private init; } = [];

    public bool IsCustom => Id.StartsWith(CustomPrefix, StringComparison.Ordinal);

    /// <summary>The device a custom controller was set up from.</summary>
    public string Device => IsCustom ? Id[CustomPrefix.Length..] : "";

    public bool Equals(ControllerType? other) {
        return other is not null && Id == other.Id;
    }

    /// <param name="device">
    ///     See <see cref="ControllerDevice.Key" />. The ID follows from it, so setting a controller up again
    ///     finds its profiles.
    /// </param>
    public static ControllerType Custom(
        string device,
        string name,
        ControllerType look,
        IEnumerable<PadControl> extras
    ) {
        return new ControllerType(CustomPrefix + device, name, look.Symbols)
            { Look = look.Look, Extras = [.. extras.Where(PadControls.IsExtra).Distinct().Order()] };
    }

    public override int GetHashCode() {
        return Id.GetHashCode(StringComparison.Ordinal);
    }

    public override string ToString() {
        return Id;
    }
}
