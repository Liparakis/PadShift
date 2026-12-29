namespace PadShift.Lab.Studio;

/// <summary>
///     When the pieces of each design came in and reacted. A page is built again after every small change, and its
///     motions go on where they were.
/// </summary>
/// <remarks>UI thread only. Holds only the designs that are shown, see <see cref="Forget" />.</remarks>
internal sealed class MotionMemory {
    private readonly Dictionary<string, Seen> _designs = [];

    /// <summary>Another page is opened, so everything comes in again.</summary>
    public void Forget() {
        _designs.Clear();
    }

    /// <summary>Compares what is shown now with what was shown last.</summary>
    /// <param name="pieces">The IDs of those that are there.</param>
    /// <param name="states">What is so now, see <see cref="LiveValue.States" />.</param>
    /// <param name="now">In milliseconds.</param>
    /// <returns>The pieces that were not there before, and what was not so before.</returns>
    public (IReadOnlySet<string> New, IReadOnlySet<string> Turned) Look(
        string design, IEnumerable<string> pieces, IEnumerable<string> states, long now
    ) {
        var (there, so) = (pieces.ToHashSet(), states.ToHashSet());
        if (!_designs.TryGetValue(design, out var seen)) {
            // What is so from the start did not happen just now.
            _designs[design] = seen = new Seen([], []) { States = so };
        }

        foreach (var gone in seen.Since.Keys.Except(there).ToList()) seen.Since.Remove(gone);
        var added = there.Where(p => seen.Since.TryAdd(p, now)).ToHashSet();
        var turned = so.Except(seen.States).ToHashSet();
        seen.States = so;
        return (added, turned);
    }

    public void React(string design, string piece, long now) {
        if (_designs.TryGetValue(design, out var seen)) seen.Reacted[piece] = now;
    }

    /// <summary>When a piece came in, and when it reacted last if it did.</summary>
    public (long Since, long? Reacted) Of(string design, string piece) {
        return _designs.TryGetValue(design, out var seen) && seen.Since.TryGetValue(piece, out var since)
            ? (since, seen.Reacted.TryGetValue(piece, out var reacted) ? reacted : null)
            : (0, null);
    }

    private sealed record Seen(Dictionary<string, long> Since, Dictionary<string, long> Reacted) {
        public HashSet<string> States { get; set; } = [];
    }
}
