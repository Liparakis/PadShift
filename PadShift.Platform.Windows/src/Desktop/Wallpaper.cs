using System.Numerics;
using System.Runtime.InteropServices;
using PadShift.Core.Geometry;
using PadShift.Platform.Windows.Native;

namespace PadShift.Platform.Windows.Desktop;

/// <param name="Path">The picture file.</param>
/// <param name="Display">The display it covers.</param>
/// <param name="IsStretched">Whether it is distorted to fit, instead of cut off.</param>
public sealed record WallpaperPicture(string Path, PixelRect Display, bool IsStretched);

/// <summary>Finds the desktop picture of a display.</summary>
/// <remarks>https://learn.microsoft.com/windows/win32/api/shobjidl_core/nn-shobjidl_core-idesktopwallpaper</remarks>
public static class Wallpaper {
    private const int Stretched = 2;

    /// <summary>
    ///     The picture on the display with this point, or null for a plain color. May wait for Windows, so not for the UI
    ///     thread.
    /// </summary>
    /// <exception cref="COMException">Windows could not tell.</exception>
    public static WallpaperPicture? At(Vector2 point) {
        var desktop = (IDesktopWallpaper) new DesktopWallpaper();
        try {
            desktop.GetMonitorDevicePathCount(out var count);
            for (var i = 0u; i < count; i++) {
                desktop.GetMonitorDevicePathAt(i, out var display);
                // Displays that were connected before are listed too, and have no place.
                if (desktop.GetMonitorRECT(display, out var place) != 0 ||
                    !place.ToPixelRect().Contains(point)) continue;
                desktop.GetWallpaper(display, out var path);
                desktop.GetPosition(out var position);
                return string.IsNullOrEmpty(path)
                    ? null
                    : new WallpaperPicture(path, place.ToPixelRect(), position == Stretched);
            }

            return null;
        } finally {
            Marshal.ReleaseComObject(desktop);
        }
    }

    [ComImport]
    [Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")]
    private class DesktopWallpaper;

    // The order is the contract. What PadShift does not use is only here to keep the place.
    [ComImport]
    [Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDesktopWallpaper {
        void SetWallpaper(
            [MarshalAs(UnmanagedType.LPWStr)] string? display,
            [MarshalAs(UnmanagedType.LPWStr)] string path
        );

        void GetWallpaper(
            [MarshalAs(UnmanagedType.LPWStr)] string? display,
            [MarshalAs(UnmanagedType.LPWStr)] out string path
        );

        void GetMonitorDevicePathAt(uint index, [MarshalAs(UnmanagedType.LPWStr)] out string display);
        void GetMonitorDevicePathCount(out uint count);

        [PreserveSig]
        int GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string display, out Win32.Rect place);

        void SetBackgroundColor(uint color);
        void GetBackgroundColor(out uint color);
        void SetPosition(int position);
        void GetPosition(out int position);
    }
}
