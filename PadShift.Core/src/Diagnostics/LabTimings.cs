using System.Diagnostics;

namespace PadShift.Core.Diagnostics;

/// <summary>Timings shown in the lab, in milliseconds. docs/CONTROLS.md explains each one.</summary>
public sealed class LabTimings {
    /// <summary>From receiving controller input to having sent the resulting output.</summary>
    public RollingStatistics Processing { get; } = new();

    public RollingStatistics Decision { get; } = new();
    public RollingStatistics SnapshotAge { get; } = new();
    public RollingStatistics Verification { get; } = new();

    /// <summary>From a decision to the overlay drawing it. Display delay is not included.</summary>
    public RollingStatistics Highlight { get; } = new();

    public RollingStatistics DiscoveryCall { get; } = new();
    public RollingStatistics DiscoveryPass { get; } = new();

    public void Clear() {
        foreach (var statistics in new[]
                     { Processing, Decision, SnapshotAge, Verification, Highlight, DiscoveryCall, DiscoveryPass }) {
            statistics.Clear();
        }
    }

    /// <param name="started">When choosing began, from <see cref="System.Diagnostics.Stopwatch.GetTimestamp" />.</param>
    /// <param name="sceneAge">In seconds.</param>
    public void AddDecision(long started, double sceneAge) {
        Decision.Add(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        SnapshotAge.Add(Math.Max(0, sceneAge) * 1000);
    }
}
