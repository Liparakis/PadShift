using System.Collections.Frozen;

namespace PadShift.Core.Settings;

/// <summary>One tunable value. The ID is saved in configuration files and must not change.</summary>
public sealed record Parameter(
    string Id,
    string GroupId,
    string Unit,
    double Minimum,
    double Maximum,
    double Step,
    Func<LabSettings, double> Get,
    Func<LabSettings, double, LabSettings> Set
) {
    public string Group => Texts.Of("value_group." + GroupId);
    public string Label => Texts.Of("value." + Id);
    public double Default => Get(LabSettings.Default);
    public bool IsSwitch => Minimum == 0 && Maximum == 1 && Step == 1;

    /// <summary>Applies a value, limited to the allowed range. A value that is not a number is ignored.</summary>
    public LabSettings Apply(LabSettings settings, double value) {
        return double.IsNaN(value) ? settings : Set(settings, Math.Clamp(value, Minimum, Maximum));
    }
}

public static class ParameterCatalog {
    public static IReadOnlyList<Parameter> All { get; } = [
        new(
            "pointer.speed", "pointer", "px/s", 200, 5000, 50, s => s.PointerSpeed,
            (s, v) => s with { PointerSpeed = v }
        ),
        new("pointer.curve", "pointer", "", 1, 4, 0.1, s => s.PointerCurve, (s, v) => s with { PointerCurve = v }),
        new(
            "pointer.accel_boost", "pointer", "x", 0, 3, 0.1, s => s.PointerAccelerationBoost,
            (s, v) => s with { PointerAccelerationBoost = v }
        ),
        new(
            "pointer.accel_time", "pointer", "s", 0, 2, 0.05, s => s.PointerAccelerationSeconds,
            (s, v) => s with { PointerAccelerationSeconds = v }
        ),
        new(
            "pointer.smoothing", "pointer", "ms", 0, 150, 5, s => s.PointerSmoothingMs,
            (s, v) => s with { PointerSmoothingMs = v }
        ),
        new(
            "pointer.precision", "pointer", "x", 0.05, 1, 0.05, s => s.PrecisionFactor,
            (s, v) => s with { PrecisionFactor = v }
        ),

        new(
            "stick.left_inner", "sticks", "", 0, 0.5, 0.01, s => s.LeftInnerDeadzone,
            (s, v) => s with { LeftInnerDeadzone = v }
        ),
        new(
            "stick.left_outer", "sticks", "", 0.6, 1, 0.01, s => s.LeftOuterDeadzone,
            (s, v) => s with { LeftOuterDeadzone = v }
        ),
        new(
            "stick.right_inner", "sticks", "", 0, 0.5, 0.01, s => s.RightInnerDeadzone,
            (s, v) => s with { RightInnerDeadzone = v }
        ),
        new(
            "stick.right_outer", "sticks", "", 0.6, 1, 0.01, s => s.RightOuterDeadzone,
            (s, v) => s with { RightOuterDeadzone = v }
        ),

        new("magnet.radius", "magnetism", "px", 0, 250, 5, s => s.MagnetRadius, (s, v) => s with { MagnetRadius = v }),
        new(
            "magnet.slowdown", "magnetism", "x", 0.1, 1, 0.05, s => s.MagnetSlowdown,
            (s, v) => s with { MagnetSlowdown = v }
        ),
        new("magnet.pull", "magnetism", "x", 0, 1.5, 0.05, s => s.MagnetPull, (s, v) => s with { MagnetPull = v }),
        new("magnet.escape", "magnetism", "", 0.2, 1, 0.05, s => s.MagnetEscape, (s, v) => s with { MagnetEscape = v }),
        new(
            "magnet.settle", "magnetism", "ms", 0, 500, 10, s => s.MagnetSettleMs,
            (s, v) => s with { MagnetSettleMs = v }
        ),

        new(
            "jump.distance", "jumps", "", 0, 5, 0.1, s => s.JumpDistanceWeight,
            (s, v) => s with { JumpDistanceWeight = v }
        ),
        new(
            "jump.alignment", "jumps", "", 0, 10, 0.1, s => s.JumpAlignmentWeight,
            (s, v) => s with { JumpAlignmentWeight = v }
        ),
        new(
            "jump.overlap", "jumps", "", 0, 1, 0.05, s => s.JumpOverlapWeight,
            (s, v) => s with { JumpOverlapWeight = v }
        ),
        new("jump.cone", "jumps", "deg", 20, 89, 1, s => s.JumpConeDegrees, (s, v) => s with { JumpConeDegrees = v }),
        new(
            "jump.repeat_delay", "jumps", "ms", 100, 1000, 10, s => s.RepeatDelayMs,
            (s, v) => s with { RepeatDelayMs = v }
        ),
        new(
            "jump.repeat_interval", "jumps", "ms", 30, 500, 5, s => s.RepeatIntervalMs,
            (s, v) => s with { RepeatIntervalMs = v }
        ),
        new(
            "jump.repeat_accel", "jumps", "x", 0.6, 1, 0.01, s => s.RepeatAcceleration,
            (s, v) => s with { RepeatAcceleration = v }
        ),
        new(
            "jump.repeat_fastest", "jumps", "ms", 20, 300, 5, s => s.RepeatFastestMs,
            (s, v) => s with { RepeatFastestMs = v }
        ),

        new(
            "click.press", "click", "", 0.05, 0.95, 0.01, s => s.ClickPressPoint,
            (s, v) => s with { ClickPressPoint = v }
        ),
        new(
            "click.release", "click", "", 0.02, 0.9, 0.01, s => s.ClickReleasePoint,
            (s, v) => s with { ClickReleasePoint = v }
        ),
        new("click.hold", "click", "ms", 0, 400, 10, s => s.ClickHoldMs, (s, v) => s with { ClickHoldMs = v }),
        new(
            "click.breakout", "click", "", 0.05, 1, 0.05, s => s.ClickHoldBreakout,
            (s, v) => s with { ClickHoldBreakout = v }
        ),

        new(
            "button.chord_stick", "buttons", "", 0.15, 0.8, 0.01, s => s.ChordStickThreshold,
            (s, v) => s with { ChordStickThreshold = v }
        ),
        new(
            "button.escape_hold", "buttons", "ms", 150, 1200, 10, s => s.EscapeHoldMs,
            (s, v) => s with { EscapeHoldMs = v }
        ),
        new(
            "button.close_hold", "buttons", "ms", 200, 2000, 50, s => s.CloseHoldMs,
            (s, v) => s with { CloseHoldMs = v }
        ),
        new("button.menu_hold", "buttons", "ms", 100, 1000, 10, s => s.MenuHoldMs, (s, v) => s with { MenuHoldMs = v }),
        new(
            "button.gesture_hold", "buttons", "ms", 200, 1500, 10, s => s.GestureHoldMs,
            (s, v) => s with { GestureHoldMs = v }
        ),
        new(
            "button.double_tap", "buttons", "ms", 120, 800, 10, s => s.DoubleTapMs, (s, v) => s with { DoubleTapMs = v }
        ),
        new(
            "button.combo_pause", "buttons", "ms", 150, 1500, 25, s => s.ComboPauseMs,
            (s, v) => s with { ComboPauseMs = v }
        ),

        new("scroll.speed", "scroll", "notches/s", 1, 60, 1, s => s.ScrollSpeed, (s, v) => s with { ScrollSpeed = v }),
        new("scroll.curve", "scroll", "", 1, 4, 0.1, s => s.ScrollCurve, (s, v) => s with { ScrollCurve = v }),

        new(
            "window.move", "windows", "px/s", 200, 5000, 50, s => s.WindowMoveSpeed,
            (s, v) => s with { WindowMoveSpeed = v }
        ),
        new(
            "window.resize", "windows", "px/s", 200, 5000, 50, s => s.WindowResizeSpeed,
            (s, v) => s with { WindowResizeSpeed = v }
        ),
        new(
            "window.handle", "windows", "px", 0, 120, 2, s => s.WindowHandleHeight,
            (s, v) => s with { WindowHandleHeight = v }
        ),
        new(
            "window.edge", "windows", "px", 0, 300, 10, s => s.WindowEdgeDistance,
            (s, v) => s with { WindowEdgeDistance = v }
        ),

        new(
            "feedback.thickness", "feedback", "px", 1, 12, 1, s => s.HighlightThickness,
            (s, v) => s with { HighlightThickness = v }
        ),
        new(
            "feedback.animation", "feedback", "ms", 0, 400, 10, s => s.HighlightAnimationMs,
            (s, v) => s with { HighlightAnimationMs = v }
        ),
        new(
            "feedback.guide", "feedback", "ms", 0, 3000, 50, s => s.GuideDelayMs, (s, v) => s with { GuideDelayMs = v }
        ),
        new(
            "feedback.rumble", "feedback", "", 0, 1, 0.05, s => s.RumbleStrength,
            (s, v) => s with { RumbleStrength = v }
        ),
        new(
            "feedback.rumble_clicks", "feedback", "", 0, 1, 1, s => s.RumbleOnClicks,
            (s, v) => s with { RumbleOnClicks = v }
        ),
        new(
            "feedback.rumble_steps", "feedback", "", 0, 1, 1, s => s.RumbleOnSteps,
            (s, v) => s with { RumbleOnSteps = v }
        ),
        new(
            "feedback.rumble_ends", "feedback", "", 0, 1, 1, s => s.RumbleAtEnds, (s, v) => s with { RumbleAtEnds = v }
        ),

        new("wheel.size", "wheels", "x", 0.6, 1, 0.05, s => s.WheelSize, (s, v) => s with { WheelSize = v }),
        new("wheel.place", "wheels", "", 0, 3, 1, s => s.WheelPlace, (s, v) => s with { WheelPlace = Math.Round(v) }),

        new("touchpad.speed", "hardware", "x", 0, 3, 0.1, s => s.TouchpadSpeed, (s, v) => s with { TouchpadSpeed = v }),
        new("gyro.speed", "hardware", "x", 0, 4, 0.1, s => s.GyroSpeed, (s, v) => s with { GyroSpeed = v }),
        new(
            "trigger.resistance", "hardware", "", 0, 1, 0.05, s => s.TriggerResistance,
            (s, v) => s with { TriggerResistance = v }
        ),
        new(
            "trigger.resistance_left", "hardware", "", 0, 1, 0.05, s => s.LeftTriggerResistance,
            (s, v) => s with { LeftTriggerResistance = v }
        ),
        new(
            "trigger.vibration", "hardware", "", 0, 1, 0.05, s => s.TriggerVibration,
            (s, v) => s with { TriggerVibration = v }
        ),

        new(
            "discovery.enabled", "discovery", "", 0, 1, 1, s => s.DiscoveryEnabled,
            (s, v) => s with { DiscoveryEnabled = v }
        ),
        new(
            "discovery.call_budget", "discovery", "ms", 1, 50, 1, s => s.DiscoveryCallBudgetMs,
            (s, v) => s with { DiscoveryCallBudgetMs = v }
        ),
        new(
            "discovery.duty", "discovery", "%", 1, 50, 1, s => s.DiscoveryDutyPercent,
            (s, v) => s with { DiscoveryDutyPercent = v }
        ),
        new(
            "discovery.burst", "discovery", "ms", 20, 1000, 10, s => s.DiscoveryBurstMs,
            (s, v) => s with { DiscoveryBurstMs = v }
        ),
        new(
            "discovery.quiet", "discovery", "ms", 0, 500, 10, s => s.DiscoveryQuietMs,
            (s, v) => s with { DiscoveryQuietMs = v }
        ),
        new(
            "discovery.idle", "discovery", "s", 1, 60, 1, s => s.DiscoveryIdleSeconds,
            (s, v) => s with { DiscoveryIdleSeconds = v }
        ),
        new(
            "discovery.verify", "discovery", "ms", 5, 200, 5, s => s.VerifyTimeoutMs,
            (s, v) => s with { VerifyTimeoutMs = v }
        ),

        new(
            "safety.fullscreen", "safety", "", 0, 1, 1, s => s.SilentInFullscreen,
            (s, v) => s with { SilentInFullscreen = v }
        )
    ];

    // Below the list, since static fields are set in this order.
    private static readonly FrozenDictionary<string, Parameter> ById = All.ToFrozenDictionary(p => p.Id);

    public static Parameter? Find(string id) {
        return ById.GetValueOrDefault(id);
    }
}
