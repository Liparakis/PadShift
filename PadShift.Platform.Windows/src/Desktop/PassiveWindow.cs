using PadShift.Platform.Windows.Native;

namespace PadShift.Platform.Windows.Desktop;

/// <summary>Window styles that keep PadShift's own windows from getting in the way.</summary>
public static class PassiveWindow {
    private const nint Topmost = -1;
    private const uint KeepPlaceNoActivate = 0x0001 | 0x0002 | 0x0010;

    /// <summary>
    ///     Clicks and element lookups pass through to whatever is below. Browsers also ignore windows
    ///     with these styles when they decide whether their page is covered.
    /// </summary>
    public static void MakeClickThrough(nint window) {
        AddStyles(window, Win32.WsExTransparent | Win32.WsExLayered | Win32.WsExNoActivate | Win32.WsExToolWindow);
    }

    /// <summary>Using the window does not take focus from the app being tested.</summary>
    public static void MakeNonActivating(nint window) {
        AddStyles(window, Win32.WsExNoActivate);
    }

    /// <summary>Windows drops a topmost window behind newer ones, so this is repeated when it is shown.</summary>
    public static void BringToTop(nint window) {
        Win32.SetWindowPos(window, Topmost, 0, 0, 0, 0, KeepPlaceNoActivate);
    }

    private static void AddStyles(nint window, long styles) {
        Win32.SetWindowLongPtr(
            window, Win32.GwlExStyle, (nint) (Win32.GetWindowLongPtr(window, Win32.GwlExStyle) | styles)
        );
    }
}
