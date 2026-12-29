using System.ComponentModel;
using System.Runtime.InteropServices;
using PadShift.Core.Geometry;
using PadShift.Platform.Windows.Native;

namespace PadShift.Platform.Windows.Desktop;

/// <summary>
///     Darkens or lightens a part of the display. Windows blends it on the graphics card, so it costs PadShift no
///     picture of that size.
/// </summary>
/// <remarks>Use it from one thread that handles window messages. Clicks pass through it.</remarks>
public sealed class TintWindow : IDisposable {
    private const string Dark = "PadShiftDim", Light = "PadShiftLight";
    private const uint Popup = 0x80000000, ByOpacity = 0x2;
    private const int WhiteBrush = 0, BlackBrush = 4;
    private const uint NoActivate = 0x0010, Show = 0x0040;
    private readonly nint _window;
    private PixelRect _area;
    private byte _opacity;

    static TintWindow() {
        Register(Dark, BlackBrush);
        Register(Light, WhiteBrush);
    }

    public TintWindow(bool isLight) {
        const long styles = Win32.WsExTransparent | Win32.WsExLayered | Win32.WsExNoActivate | Win32.WsExToolWindow;
        _window = Win32.CreateWindowEx(
            (uint) styles, isLight ? Light : Dark, "PadShift overlay", Popup, 0, 0, 0, 0, 0, 0, 0, 0
        );
        if (_window == 0) throw new Win32Exception();
    }

    public void Dispose() {
        Win32.DestroyWindow(_window);
    }

    /// <param name="opacity">From 0, which hides it, to 255.</param>
    /// <param name="above">The window that stays in front of it.</param>
    public void Set(byte opacity, PixelRect area, nint above) {
        if (opacity == _opacity && (opacity == 0 || area == _area)) return;
        var isInPlace = _opacity != 0 && area == _area;
        (_opacity, _area) = (opacity, area);
        if (opacity == 0) {
            Win32.ShowWindowAsync(_window, 0);
            return;
        }

        Win32.SetLayeredWindowAttributes(_window, 0, opacity, ByOpacity);
        if (!isInPlace)
            Win32.SetWindowPos(_window, above, area.Left, area.Top, area.Width, area.Height, NoActivate | Show);
    }

    // Windows handles every message itself, so none of our code runs for these windows.
    private static void Register(string name, int brush) {
        var plain = new Win32.WindowClass {
            Procedure = NativeLibrary.GetExport(NativeLibrary.Load("user32"), "DefWindowProcW"),
            Background = Win32.GetStockObject(brush), Name = name
        };
        if (Win32.RegisterClass(plain) == 0) throw new Win32Exception();
    }
}
