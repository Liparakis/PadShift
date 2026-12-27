using PadShift.Core.Input;

namespace PadShift.Core.Settings;

/// <summary>
///     Every value that can be tuned while the lab runs. Immutable, so the input thread can read one
///     consistent set while the panel replaces it. <see cref="ParameterCatalog" /> gives each value its
///     stable ID, range, and label.
/// </summary>
public sealed record LabSettings {
    public static LabSettings Default { get; } = new();

    /// <summary>Which control plays which role. Not a tunable number, so it is not in the catalog.</summary>
    public ControlMap Controls { get; init; } = ControlMap.Default;

    /// <summary>What the quick menu holds.</summary>
    public QuickMenuLayout Menu { get; init; } = QuickMenuLayout.Default;

    /// <summary>What the second wheel holds. It opens from a slice of the first, or from a button.</summary>
    public QuickMenuLayout SecondMenu { get; init; } = QuickMenuLayout.SecondDefault;

    // Pointer
    public double PointerSpeed { get; init; } = 1500;
    public double PointerCurve { get; init; } = 1.8;
    public double PointerAccelerationBoost { get; init; } = 0.6;
    public double PointerAccelerationSeconds { get; init; } = 0.5;
    public double PointerSmoothingMs { get; init; } = 20;
    public double PrecisionFactor { get; init; } = 0.25;

    // Sticks
    public double LeftInnerDeadzone { get; init; } = 0.12;
    public double LeftOuterDeadzone { get; init; } = 0.95;
    public double RightInnerDeadzone { get; init; } = 0.12;
    public double RightOuterDeadzone { get; init; } = 0.95;

    // Magnetism
    public double MagnetRadius { get; init; } = 60;
    public double MagnetSlowdown { get; init; } = 0.5;
    public double MagnetPull { get; init; } = 0.35;
    public double MagnetEscape { get; init; } = 0.85;
    public double MagnetSettleMs { get; init; } = 120;

    // Jumps
    public double JumpDistanceWeight { get; init; } = 1;
    public double JumpAlignmentWeight { get; init; } = 2.5;
    public double JumpOverlapWeight { get; init; } = 0.5;
    public double JumpConeDegrees { get; init; } = 65;
    public double RepeatDelayMs { get; init; } = 350;
    public double RepeatIntervalMs { get; init; } = 120;
    public double RepeatAcceleration { get; init; } = 0.92;
    public double RepeatFastestMs { get; init; } = 55;

    // Click
    public double ClickPressPoint { get; init; } = 0.45;
    public double ClickReleasePoint { get; init; } = 0.3;
    public double ClickHoldMs { get; init; } = 90;
    public double ClickHoldBreakout { get; init; } = 0.3;

    // Buttons
    public double ChordStickThreshold { get; init; } = 0.35;
    public double EscapeHoldMs { get; init; } = 400;
    public double CloseHoldMs { get; init; } = 500;
    public double MenuHoldMs { get; init; } = 220;
    public double GestureHoldMs { get; init; } = 450;
    public double DoubleTapMs { get; init; } = 250;
    public double ComboPauseMs { get; init; } = 400;
    public GestureTimes GestureTimes => new(GestureHoldMs / 1000, DoubleTapMs / 1000, ComboPauseMs / 1000);

    // Scroll
    public double ScrollSpeed { get; init; } = 14;
    public double ScrollCurve { get; init; } = 2;

    // Windows
    public double WindowMoveSpeed { get; init; } = 1600;
    public double WindowResizeSpeed { get; init; } = 1200;
    public double WindowHandleHeight { get; init; } = 40;
    public double WindowEdgeDistance { get; init; } = 60;

    // Feedback
    public double HighlightThickness { get; init; } = 3;
    public double HighlightAnimationMs { get; init; } = 80;
    public double GuideDelayMs { get; init; } = 250;

    public double RumbleStrength { get; init; } = 0.35;

    // 1 or 0 for each reason to vibrate. Warnings, and stopping PadShift, always do.
    public double RumbleOnClicks { get; init; } = 1;
    public double RumbleOnSteps { get; init; } = 1;
    public double RumbleAtEnds { get; init; } = 1;

    // Wheels
    public double WheelSize { get; init; } = 1;

    /// <summary>A <see cref="WheelPlace" />.</summary>
    public double WheelPlace { get; init; }

    // What only some controllers have. Off until chosen.
    public double TouchpadSpeed { get; init; }
    public double GyroSpeed { get; init; }
    public double TriggerResistance { get; init; }
    public double LeftTriggerResistance { get; init; }
    public double TriggerVibration { get; init; }

    // Discovery
    public double DiscoveryEnabled { get; init; } = 1;
    public double DiscoveryCallBudgetMs { get; init; } = 8;
    public double DiscoveryDutyPercent { get; init; } = 10;
    public double DiscoveryBurstMs { get; init; } = 400;
    public double DiscoveryQuietMs { get; init; } = 80;
    public double DiscoveryIdleSeconds { get; init; } = 5;
    public double VerifyTimeoutMs { get; init; } = 30;

    // Safety
    public double SilentInFullscreen { get; init; } = 1;

    /// <summary>The same settings with other controls. Creates nothing when they are the same.</summary>
    public LabSettings WithControls(ControlMap controls) {
        return Controls.Equals(controls) ? this : this with { Controls = controls };
    }
}
