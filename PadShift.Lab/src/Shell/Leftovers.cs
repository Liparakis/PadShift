using Avalonia.Threading;

namespace PadShift.Lab.Shell;

/// <summary>
///     Gives back what a page or a controller before took. Its texts and pictures lie outside of the runtime's memory,
///     so the runtime does not see how much that is, and would keep several of them.
/// </summary>
internal static class Leftovers {
    /// <summary>Call on the UI thread, when the old one is let go and before the new one is built.</summary>
    public static void Clear() {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        // The window still shows the one before until the next one is drawn.
        Dispatcher.UIThread.Post(GC.Collect, DispatcherPriority.Background);
    }
}
