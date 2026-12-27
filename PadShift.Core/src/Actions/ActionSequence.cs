using System.Collections.Immutable;
using System.Globalization;

namespace PadShift.Core.Actions;

/// <param name="Action">The ID of an action. Never a sequence, so none can start itself.</param>
/// <param name="WaitMs">What to wait before it, on top of <see cref="ActionSequence.Gap" />.</param>
public readonly record struct SequenceStep(string Action, int WaitMs);

/// <summary>
///     Actions that run one after the other. Written as their IDs with a space between, such as
///     <c>padshift:copy padshift:paste@500</c>.
/// </summary>
public sealed record ActionSequence(ImmutableArray<SequenceStep> Steps) {
    public const int MostSteps = 32;
    public const int LongestWaitMs = 10_000;

    /// <summary>Seconds between two steps, so an app can take in one before the next.</summary>
    public const double Gap = 0.12;

    /// <returns>Null when it is empty, too long, or not a sequence.</returns>
    public static ActionSequence? Parse(string? text) {
        if (string.IsNullOrEmpty(text)) return null;
        var steps = ImmutableArray.CreateBuilder<SequenceStep>();
        foreach (var part in text.Split(' ')) {
            var at = part.IndexOf('@', StringComparison.Ordinal);
            var (id, wait) = (at < 0 ? part : part[..at], 0);
            if (at >= 0 && !int.TryParse(
                    part.AsSpan(at + 1), NumberStyles.None, CultureInfo.InvariantCulture, out wait
                )) return null;
            if (!BuiltInActions.IsActionId(id) || wait > LongestWaitMs || steps.Count == MostSteps) return null;
            steps.Add(new SequenceStep(id, wait));
        }

        return new ActionSequence(steps.ToImmutable());
    }

    public override string ToString() {
        return string.Join(
            ' ',
            Steps.Select(s =>
                s.WaitMs == 0 ? s.Action : string.Create(CultureInfo.InvariantCulture, $"{s.Action}@{s.WaitMs}")
            )
        );
    }
}
