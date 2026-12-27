namespace PadShift.Core.Discovery;

/// <summary>
///     How much of an app is read. Expensive apps move down this list. Lower levels find fewer targets
///     and cost the app less. The pointer works at every level.
/// </summary>
public enum DiscoveryLevel {
    /// <summary>Everything visible in the window.</summary>
    Full,

    /// <summary>Only the area around the pointer.</summary>
    Near,

    /// <summary>A sparse grid of point lookups. Small targets are missed.</summary>
    Points,

    /// <summary>Nothing is read.</summary>
    Off
}
