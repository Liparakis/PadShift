using System.Diagnostics;

namespace PadShift.Platform.Windows.Native;

/// <summary>The one clock that the session, discovery, and overlay share. Seconds, only moving forward.</summary>
public static class MonotonicClock {
    public static double Now => (double) Stopwatch.GetTimestamp() / Stopwatch.Frequency;
}
