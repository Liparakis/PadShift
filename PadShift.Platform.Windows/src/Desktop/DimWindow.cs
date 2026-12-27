using System.ComponentModel;
using System.Runtime.InteropServices;
using PadShift.Core.Geometry;
using PadShift.Platform.Windows.Native;

namespace PadShift.Platform.Windows.Desktop;

/// <summary>
///     Darkens one display. Windows blends it on the graphics card, so it costs PadShift no picture of the whole
///     display.
/// </summary>
/// <remarks>Use it from one thread that handles window messages. Clicks pass through it.</remarks>
public sealed class DimWindow : IDisposable {
    private const string ClassName = "PadShiftDim";
    private const uint Popup = 0x80000000, ByOpacity = 0x2;
    private const int BlackBrush = 4;
    private const uint NoActivate = 0x0010, Show = 0x0040;
    private readonly PixelRect _display;
    private readonly nint _window;
    private byte _opacity;

    static DimWindow() {
        // Windows handles every message itself, so none of our code runs for this window.
        var plain = new Win32.WindowClass {
            Procedure = NativeLibrary.GetExport(NativeLibrary.Load("user32"), "DefWindowProcW"),
            Background = Win32.GetStockObject(BlackBrush), Name = ClassName
        };
        if (Win32.RegisterClass(plain) == 0) throw new Win32Exception();
    }

    public DimWindow(PixelRect display) {
        _display = display;
        const long styles = Win32.WsExTransparent | Win32.WsExLayered | Win32.WsExNoActivate | Win32.WsExToolWindow;
        _window = Win32.CreateWindowEx(
            (uint) styles, ClassName, "PadShift overlay", Popup, display.Left, display.Top, display.Width,
            display.Height, 0, 0, 0, 0
        );
        if (_window == 0) throw new Win32Exception();
    }

    public void Dispose() {
        Win32.DestroyWindow(_window);
    }

    /// <param name="opacity">From 0, which hides it, to 255.</param>
    /// <param name="above">The window that stays in front of it.</param>
    public void Set(byte opacity, nint above) {
        if (opacity == _opacity) return;
        var wasHidden = _opacity == 0;
        _opacity = opacity;
        if (opacity == 0) {
            Win32.ShowWindowAsync(_window, 0);
            return;
        }

        Win32.SetLayeredWindowAttributes(_window, 0, opacity, ByOpacity);
        if (wasHidden) {
            Win32.SetWindowPos(
                _window, above, _display.Left, _display.Top, _display.Width, _display.Height, NoActivate | Show
            );
        }
    }
}
