using PadShift.Core.Settings;

namespace PadShift.Core.Calibration;

/// <summary>Improves the pointer over a few rounds of targets. Reaching far ones and hitting small ones are judged apart.</summary>
/// <remarks>Each part keeps a change only when its own targets did not get harder, so a fix for one never costs the other.</remarks>
public sealed class PointerRounds(LabSettings start, Abilities abilities) {
    public const int Most = 3;
    private bool _isPrecisionDone;
    private bool _isReachDone;

    private (LabSettings Settings, Abilities Abilities) _kept = (start, abilities);
    private IReadOnlyCollection<AimTry> _large = [];
    private IReadOnlyCollection<AimTry> _small = [];

    /// <summary>What to try in the next round, and the result after the last.</summary>
    public LabSettings Settings { get; private set; } = start;

    public Abilities Abilities { get; private set; } = abilities;

    public int Round { get; private set; }

    /// <summary>Misses per target, in the first round and with what was kept.</summary>
    public (double Before, double After) LargeMisses { get; private set; }

    public (double Before, double After) SmallMisses { get; private set; }

    /// <returns>True when there is a change to try in another round.</returns>
    public bool Add(IReadOnlyCollection<AimTry> tries) {
        var (large, small) = (tries.Where(t => !t.IsSmall).ToList(), tries.Where(t => t.IsSmall).ToList());
        if (Round == 0) (LargeMisses, SmallMisses) = ((Misses(large), 0), (Misses(small), 0));
        if (Round == 0 || CalibrationAdvice.Effort(large) <= CalibrationAdvice.Effort(_large)) _large = large;
        else {
            Settings = Settings with { PointerSpeed = _kept.Settings.PointerSpeed };
            _isReachDone = true;
        }

        if (Round == 0 || CalibrationAdvice.Effort(small) <= CalibrationAdvice.Effort(_small)) _small = small;
        else {
            var old = _kept.Settings;
            Settings = Settings with {
                PointerCurve = old.PointerCurve, MagnetPull = old.MagnetPull, MagnetSlowdown = old.MagnetSlowdown
            };
            Abilities = _kept.Abilities;
            _isPrecisionDone = true;
        }

        LargeMisses = (LargeMisses.Before, Misses(_large));
        SmallMisses = (SmallMisses.Before, Misses(_small));
        _kept = (Settings, Abilities);
        if (++Round == Most) return false;
        if (!_isReachDone) Settings = CalibrationAdvice.Reach(Settings, _large);
        if (!_isPrecisionDone && CalibrationAdvice.IsImprecise(_small)) {
            Settings = CalibrationAdvice.Precision(Settings, _small);
            // Without either, only the speed curve could help on a small item.
            if ((Abilities & (Abilities.Magnet | Abilities.Slowdown)) == 0) Abilities |= Abilities.Slowdown;
        }

        return (Settings, Abilities) != _kept;
    }

    private static double Misses(IReadOnlyCollection<AimTry> tries) {
        return tries.Count == 0 ? 0 : tries.Average(t => t.Overshoots);
    }
}
