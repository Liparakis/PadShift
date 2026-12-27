namespace PadShift.Platform.Windows.Updates;

/// <summary>What <see cref="AppUpdates" /> is doing and what it found, all from the same moment.</summary>
/// <param name="CanUpdate">False for a copy that was built or unpacked instead of installed.</param>
/// <param name="Version">The version that runs, or null for a copy that was not installed.</param>
/// <param name="Ready">The downloaded version that waits for PadShift to close, or null.</param>
/// <param name="HasFailed">Whether the last check did not work, such as without a connection. It is tried again.</param>
/// <param name="Progress">Percent of a download that is running, or null.</param>
/// <param name="LastCheck">When it last looked and got an answer, or null.</param>
public sealed record UpdateState(
    UpdateChannel Channel,
    bool CanUpdate,
    string? Version,
    string? Ready = null,
    bool HasFailed = false,
    bool IsChecking = false,
    int? Progress = null,
    DateTimeOffset? LastCheck = null
);
