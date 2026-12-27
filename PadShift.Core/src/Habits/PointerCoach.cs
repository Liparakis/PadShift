using PadShift.Core.Calibration;
using PadShift.Core.Settings;

namespace PadShift.Core.Habits;

/// <summary>How far everyday use has moved the pointer away from the profile. 1 is no change.</summary>
/// <param name="Speed">From how large items are reached.</param>
/// <param name="Hold">From how small items are hit. More makes small tilts finer and items firmer.</param>
public readonly record struct Tuning(double Speed, double Hold) {
    public static Tuning None { get; } = new(1, 1);

    public LabSettings ApplyTo(LabSettings settings) {
        return settings with {
            PointerSpeed = settings.PointerSpeed * Speed,
            PointerCurve = settings.PointerCurve * Hold,
            MagnetPull = settings.MagnetPull * Hold,
            MagnetSlowdown = Math.Clamp(settings.MagnetSlowdown / Hold, 0.1, 1)
        };
    }
}

/// <summary>Fits the pointer to the user's hand in steps too small to notice, from ordinary clicks.</summary>
/// <remarks>
///     It works on top of the profile, so the user's own numbers stay as they are. After every step the next clicks tell
///     whether it helped. If it did not, the step is taken back. Input thread only, except <see cref="Tuning" />.
/// </remarks>
public sealed class PointerCoach {
    public const int Batch = 15;
    private const double Step = 0.04;
    private const double Worse = 1.08;

    private const double Slowest = 0.75, Fastest = 1.35, Loosest = 0.8, Firmest = 1.4;

    // Slower than this is someone reading or thinking, not someone moving.
    private const double LongestTry = 6;

    private readonly List<AimTry> _tries = [];
    private (LabSettings From, Tuning By, LabSettings Result)? _applied;
    private Tuning _before = Tuning.None;
    private double _effortBefore = double.PositiveInfinity;
    private volatile Tuple<Tuning>? _tuning;

    /// <summary>Safe from any thread.</summary>
    public Tuning Tuning => _tuning?.Item1 ?? Tuning.None;

    /// <returns>True when the tuning changed.</returns>
    public bool Add(AimTry one) {
        if (one.Seconds is <= 0 or > LongestTry || one.Distance < 2 * one.Size) return false;
        _tries.Add(one);
        if (_tries.Count < Batch) return false;
        var effort = CalibrationAdvice.Effort(_tries);
        var old = Tuning;
        var next = effort > _effortBefore * Worse ? _before : Next(old);
        // After a step back the next batch starts from a clean comparison.
        _effortBefore = next == _before && next != old ? double.PositiveInfinity : effort;
        _before = old;
        _tries.Clear();
        Set(next);
        return next != old;
    }

    public LabSettings Apply(LabSettings settings) {
        var tuning = Tuning;
        if (tuning == Tuning.None) return settings;
        if (_applied is { } last && ReferenceEquals(last.From, settings) && last.By == tuning) return last.Result;
        var result = tuning.ApplyTo(settings);
        _applied = (settings, tuning, result);
        return result;
    }

    /// <summary>Safe from any thread. The next clicks are then judged from here.</summary>
    public void Set(Tuning tuning) {
        _tuning = Tuple.Create(
            new Tuning(Math.Clamp(tuning.Speed, Slowest, Fastest), Math.Clamp(tuning.Hold, Loosest, Firmest))
        );
    }

    // The same judgement as the calibration, but only its direction. The step is always small.
    private Tuning Next(Tuning now) {
        var speed = Math.Sign(
            CalibrationAdvice.Reach(LabSettings.Default, _tries).PointerSpeed - LabSettings.Default.PointerSpeed
        );
        return new Tuning(
            now.Speed * (1 + speed * Step), now.Hold * (CalibrationAdvice.IsImprecise(_tries) ? 1 + Step : 1)
        );
    }
}
