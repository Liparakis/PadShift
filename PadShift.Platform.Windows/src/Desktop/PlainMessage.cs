using PadShift.Platform.Windows.Native;

namespace PadShift.Platform.Windows.Desktop;

/// <summary>A message of Windows itself, for when PadShift has no window to show one.</summary>
public static class PlainMessage {
    /// <summary>Waits until it is closed.</summary>
    public static void Show(string title, string text) {
        const uint warning = 0x30;
        Win32.MessageBoxW(0, text, title, warning);
    }
}
