namespace PadShift.Platform.Windows.Updates;

/// <summary>Which new versions PadShift gets by itself.</summary>
public enum UpdateChannel {
    /// <summary>None. PadShift does not go online.</summary>
    Off,

    /// <summary>Only finished versions.</summary>
    Release,

    /// <summary>Also versions that are still being tested. A finished version that is newer replaces them.</summary>
    Beta,
}
