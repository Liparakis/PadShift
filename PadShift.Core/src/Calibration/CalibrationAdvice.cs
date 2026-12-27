using PadShift.Core.Habits;
using PadShift.Core.Settings;

namespace PadShift.Core.Calibration;

/// <summary>One target of the pointer test.</summary>
/// <param name="Distance">From the pointer to the middle of the target, in the same unit as <paramref name="Size" />.</param>
/// <param name="Seconds">From when the target appeared to the click on it.</param>
/// <param name="Overshoots">How often the pointer left the target again before the click.</param>
/// <param name="Landing">The part of the time after the target was first reached, or 0 when not measured.</param>
public sealed record AimTry(double Distance, double Size, double Seconds, int Overshoots, double Landing = 0) {
    // shortcut: pixels, so on a dense display fewer items count as small. Use the display's scale if that matters.
    private const double LargestSmall = 30;

    /// <summary>Hitting it takes precision. Reaching a larger one only takes speed.</summary>
    public bool IsSmall => Size < LargestSmall;
}

/// <summary>What was measured of the controller and the hands. All values go from 0 to 1.</summary>
/// <param name="Rest">The farthest a stick strayed while nobody touched it.</param>
/// <param name="Reach">How far a stick tilts in its weakest direction.</param>
public sealed record StickRange(double Rest, double Reach);

/// <summary>Turns measurements into settings. Pure, so the same test always gives the same advice.</summary>
public static class CalibrationAdvice {
    private const double DeadzoneMargin = 0.04;

    private const double ReachMargin = 0.03;

    // A lighter stick than this was not really pushed all the way round.
    private const double LeastReach = 0.6;

    private const double LargestDeadzone = 0.35;

    // Where a click starts, as a share of how far the trigger is usually pulled, and where it ends as a share of that.
    private const double PressShare = 0.45;

    private const double ReleaseShare = 0.67;

    // shortcut: a rough pace for a stick (Fitts's law), not measured on real players. Fit it once there is data of
    // many.
    private const double PaceBase = 0.35;
    private const double PacePerBit = 0.22;
    private const double ManyOvershoots = 0.5;
    private const double FewOvershoots = 0.25;

    private const double Slow = 1.25;

    // Fewer targets of one kind than this say little.
    private const int Enough = 4;

    // Longer than this on a target before the click is fiddling, not clicking.
    private const double Fiddling = 0.6;

    /// <summary>Makes what everyday use has taught part of the settings.</summary>
    public static LabSettings Learned(LabSettings settings, Tuning tuning) {
        return tuning == Tuning.None ? settings : Limit(settings, tuning.ApplyTo(settings));
    }

    public static LabSettings Sticks(LabSettings settings, StickRange left, StickRange right) {
        return Limit(
            settings, settings with {
                LeftInnerDeadzone = Deadzone(left), LeftOuterDeadzone = Outer(left, settings.LeftOuterDeadzone),
                RightInnerDeadzone = Deadzone(right), RightOuterDeadzone = Outer(right, settings.RightOuterDeadzone)
            }
        );
    }

    /// <param name="peaks">The deepest point of each pull.</param>
    public static LabSettings Trigger(LabSettings settings, IReadOnlyCollection<double> peaks) {
        if (peaks.Count == 0) return settings;
        var press = Median(peaks) * PressShare;
        return Limit(settings, settings with { ClickPressPoint = press, ClickReleasePoint = press * ReleaseShare });
    }

    /// <summary>
    ///     The top speed that suits how large targets were reached. Slower after shooting past, faster after arriving
    ///     late but clean.
    /// </summary>
    public static LabSettings Reach(LabSettings settings, IEnumerable<AimTry> tries) {
        var large = tries.Where(t => !t.IsSmall).ToList();
        if (large.Count < Enough) return settings;
        var overshoots = large.Average(t => t.Overshoots);
        var pace = Median([.. large.Select(Pace)]);
        var change = overshoots >= ManyOvershoots ? 1 - 0.3 * Math.Min(1, overshoots / 2)
            : overshoots <= FewOvershoots && pace >= Slow ? 1 + Math.Min(0.4, 0.3 * (pace - 1)) : 1;
        return Limit(settings, settings with { PointerSpeed = settings.PointerSpeed * change });
    }

    /// <summary>Finer small tilts and a firmer hold for someone who misses small targets. The top speed stays.</summary>
    public static LabSettings Precision(LabSettings settings, IEnumerable<AimTry> tries) {
        var small = tries.Where(t => t.IsSmall).ToList();
        if (!IsImprecise(small)) return settings;
        var strength = Math.Clamp(
            Math.Max(small.Average(t => t.Overshoots) / 2, Median([.. small.Select(t => t.Landing)]) / (3 * Fiddling)),
            0.3, 1
        );
        return Limit(
            settings, settings with {
                PointerCurve = settings.PointerCurve + 0.6 * strength,
                MagnetPull = settings.MagnetPull + 0.25 * strength,
                MagnetSlowdown = settings.MagnetSlowdown - 0.2 * strength
            }
        );
    }

    public static bool IsImprecise(IEnumerable<AimTry> tries) {
        var small = tries.Where(t => t.IsSmall).ToList();
        return small.Count >= Enough && (small.Average(t => t.Overshoots) >= ManyOvershoots ||
                                         Median([.. small.Select(t => t.Landing)]) >= Fiddling);
    }

    /// <summary>How hard the targets were to click, to compare two rounds. Lower is better.</summary>
    public static double Effort(IReadOnlyCollection<AimTry> tries) {
        return tries.Count == 0
            ? double.PositiveInfinity
            : Median([.. tries.Select(Pace)]) + 0.3 * tries.Average(t => t.Overshoots);
    }

    // 1 is the usual time for a target of this distance and size.
    private static double Pace(AimTry t) {
        return t.Seconds / (PaceBase + PacePerBit * Math.Log2(t.Distance / Math.Max(1, t.Size) + 1));
    }

    private static double Deadzone(StickRange stick) {
        return Math.Min(LargestDeadzone, stick.Rest + DeadzoneMargin);
    }

    private static double Outer(StickRange stick, double current) {
        return stick.Reach < LeastReach ? current : stick.Reach - ReachMargin;
    }

    private static double Median(IReadOnlyCollection<double> values) {
        var sorted = values.Order().ToList();
        return (sorted[(sorted.Count - 1) / 2] + sorted[sorted.Count / 2]) / 2;
    }

    // On the steps of the catalog, so the sliders show exactly what is used.
    private static LabSettings Limit(LabSettings before, LabSettings after) {
        return ParameterCatalog.All.Aggregate(
            after, (s, p) =>
                p.Get(s) == p.Get(before)
                    ? s
                    : p.Apply(s, Math.Round(p.Minimum + Math.Round((p.Get(s) - p.Minimum) / p.Step) * p.Step, 4))
        );
    }
}
