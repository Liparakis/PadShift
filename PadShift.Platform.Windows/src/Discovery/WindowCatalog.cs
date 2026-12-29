using System.Collections.Immutable;
using PadShift.Core.Geometry;
using PadShift.Core.Scene;
using PadShift.Platform.Windows.Native;

namespace PadShift.Platform.Windows.Discovery;

/// <param name="IsOfShell">A part of Windows that is only there while it is used, such as the Start menu.</param>
/// <param name="Content">The window whose interface is read. Only the desktop has another one than itself.</param>
internal sealed record CatalogWindow(
    nint Handle,
    nint Content,
    nint Group,
    string App,
    string Page,
    PixelRect Bounds,
    ImmutableArray<PixelRect> Visible,
    bool IsActive,
    bool HasTitleBar,
    bool IsOfShell
);

/// <summary>
///     Lists the windows a user can see, front first. Uses only information Windows already holds, so
///     it costs other apps nothing.
/// </summary>
internal sealed class WindowCatalog {
    private const int CloakedAttribute = 14;

    // More than there are displays.
    private const int MostUnlisted = 16;
    private readonly Dictionary<nint, (uint Process, string App, nint Content)> _apps = [];
    private readonly List<nint> _handles = [];
    private readonly Dictionary<nint, (int Title, string Page)> _pages = [];

    public List<CatalogWindow> Read() {
        var handles = _handles;
        handles.Clear();
        Win32.EnumWindows(
            (window, _) => {
                if (IsSeen(window)) handles.Add(window);
                return true;
            }, 0
        );

        var unlisted = AddUnlisted(handles);
        var bounds = handles.ConvertAll(Win32.FrameBounds);
        var visible = VisibilityMap.Compute(bounds);
        var active = Win32.GetAncestor(Win32.GetForegroundWindow(), Win32.GaRootOwner);
        var result = new List<CatalogWindow>(handles.Count);
        for (var i = 0; i < handles.Count; i++) {
            if (visible[i].IsEmpty) continue;
            var handle = handles[i];
            var (app, content) = Identify(handle);
            var group = Win32.GetAncestor(handle, Win32.GaRootOwner);

            result.Add(
                new CatalogWindow(
                    handle, content, group, app, PageOf(handle), bounds[i], visible[i], group == active,
                    HasTitleBar(handle), i < unlisted
                )
            );
        }

        // Removing is allowed while going through a dictionary.
        foreach (var known in _apps.Keys) {
            if (!handles.Contains(known)) _apps.Remove(known);
        }

        foreach (var known in _pages.Keys) {
            if (!handles.Contains(known)) _pages.Remove(known);
        }

        return result;
    }

    /// <summary>
    ///     Adds the Start menu, the window overview, quick settings and the like. They lie above all others, but Windows
    ///     does not list them. The overview has one window on each display, and only one of those is in front.
    /// </summary>
    /// <returns>How many were added, all at the front.</returns>
    private static int AddUnlisted(List<nint> handles) {
        var front = Win32.GetForegroundWindow();
        if (front == 0 || handles.Contains(front) || !IsSeen(front) ||
            Win32.GetAncestor(front, Win32.GaRoot) != front) return 0;
        Win32.GetWindowThreadProcessId(front, out var process);
        var type = Win32.ClassName(front);
        var others = 0;
        for (var next = Win32.FindWindowEx(0, 0, type, null); next != 0 && others < MostUnlisted;
             next = Win32.FindWindowEx(0, next, type, null)) {
            Win32.GetWindowThreadProcessId(next, out var owner);
            if (next == front || owner != process || handles.Contains(next) || !IsSeen(next)) continue;
            handles.Insert(others++, next);
        }

        handles.Insert(0, front);
        return others + 1;
    }

    // The title only tells pages apart. It is hashed at once and never stored or shown.
    private string PageOf(nint window) {
        var title = Win32.TitleHash(window);
        if (_pages.TryGetValue(window, out var known) && known.Title == title) return known.Page;
        var page = $"{window:x}:{title:x8}";
        _pages[window] = (title, page);
        return page;
    }

    // Apps that draw their own title bar keep this style too, since Windows needs it to move and snap them.
    private static bool HasTitleBar(nint window) {
        return (Win32.GetWindowLongPtr(window, Win32.GwlStyle) & Win32.WsCaption) == Win32.WsCaption;
    }

    public static bool IsSeen(nint window) {
        if (!Win32.IsWindowVisible(window) || Win32.IsIconic(window)) return false;
        var style = (long) Win32.GetWindowLongPtr(window, Win32.GwlExStyle);
        if ((style & Win32.WsExTransparent) != 0) return false;
        if ((style & Win32.WsExLayered) != 0 &&
            Win32.GetLayeredWindowAttributes(window, out _, out var alpha, out var flags) && (flags & 2) != 0 &&
            alpha == 0) return false;
        return Win32.DwmGetWindowAttribute(window, CloakedAttribute, out int cloaked, sizeof(int)) != 0 || cloaked == 0;
    }

    private (string App, nint Content) Identify(nint window) {
        Win32.GetWindowThreadProcessId(window, out var process);
        if (_apps.TryGetValue(window, out var known) && known.Process == process) return (known.App, known.Content);
        var type = Win32.ClassName(window);
        var app = $"{Win32.ProcessName(process)}/{type}";
        var content = type is "Progman" or "WorkerW" ? DesktopIcons(window) : window;
        _apps[window] = (process, app, content);
        return (app, content);
    }

    // Wallpaper programs put their own window into the desktop, and asking one of those can take half a
    // second. So only the list of icons is read.
    private static nint DesktopIcons(nint desktop) {
        var view = Win32.FindWindowEx(desktop, 0, "SHELLDLL_DefView", null);
        var icons = view == 0 ? 0 : Win32.FindWindowEx(view, 0, "SysListView32", null);
        return icons == 0 ? desktop : icons;
    }
}
