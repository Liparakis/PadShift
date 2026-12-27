using System.Numerics;
using PadShift.Core.Scene;

namespace PadShift.Core.Discovery;

/// <summary>What navigation needs right now. Discovery does nothing while <see cref="Wanted" /> is false.</summary>
public readonly record struct DiscoveryDemand(bool Wanted, Vector2 Pointer);

public enum CheckResult {
    Pending,
    Confirmed,
    Changed
}

/// <summary>
///     Supplies the scene. No member waits for another application, so all are safe on the input thread.
/// </summary>
public interface IDiscovery {
    SceneSnapshot Current { get; }

    void SetDemand(DiscoveryDemand demand);

    /// <summary>Reports that PadShift itself changed the window under the pointer, for example by scrolling.</summary>
    void ReportChange(long windowId);

    /// <summary>Starts asking the app whether a target is still where the snapshot says.</summary>
    void BeginCheck(Target target);

    /// <summary>The answer to the latest check.</summary>
    CheckResult PollCheck();
}
