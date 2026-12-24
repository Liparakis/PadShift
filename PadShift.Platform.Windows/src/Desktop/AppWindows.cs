using PadShift.Platform.Windows.Discovery;
using PadShift.Platform.Windows.Native;

namespace PadShift.Platform.Windows.Desktop;

/// <summary>Names the apps that windows belong to, by program file name in lower case, such as <c>chrome</c>.</summary>
public static class AppWindows
{
    private const string StoreAppFrame = "applicationframehost";
    // Draws the screen. Its window is not one the user can see.
    private const string WindowManager = "dwm";

    /// <summary>Apps with a window the user can open, without PadShift. Any thread. Costs other apps nothing.</summary>
    public static IReadOnlyList<string> Open()
    {
        var apps = new SortedSet<string>(StringComparer.Ordinal);
        Win32.EnumWindows((window, _) =>
        {
            var isTool = ((long)Win32.GetWindowLongPtr(window, Win32.GwlExStyle) & Win32.WsExToolWindow) != 0;
            // A minimized window is still an open app.
            if (!isTool && Win32.Title(window).Length > 0 && (Win32.IsIconic(window) || WindowCatalog.IsSeen(window)) && NameOf(window) is { } app and not WindowManager) apps.Add(app);
            return true;
        }, 0);
        return [.. apps];
    }

    /// <summary>The app of a window, or null for PadShift itself and for a window that is gone.</summary>
    internal static string? NameOf(nint window)
    {
        Win32.GetWindowThreadProcessId(window, out var process);
        if (process == 0 || process == Environment.ProcessId) return null;
        var name = Win32.ProcessName(process);

        // Windows puts Store apps in a frame of its own. The app is inside.
        if (name != StoreAppFrame) return name;
        var inner = Win32.FindWindowEx(window, 0, "Windows.UI.Core.CoreWindow", null);
        if (inner == 0) return name;
        Win32.GetWindowThreadProcessId(inner, out var owner);
        return Win32.ProcessName(owner);
    }
}
