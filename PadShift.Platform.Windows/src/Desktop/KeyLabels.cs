using System.Collections.Concurrent;
using PadShift.Platform.Windows.Native;

namespace PadShift.Platform.Windows.Desktop;

/// <summary>What each key types in the keyboard language of the app in front. Safe from any thread.</summary>
/// <remarks>Bounded by the installed languages, with about a hundred entries each. A language never changes its keys.</remarks>
public static class KeyLabels {
    private const uint KeyOfScanCode = 3;
    private const int ShiftKey = 0x10;

    private const byte Down = 0x80;

    // Without it, asking about an accent key would add that accent to the user's next letter.
    private const uint KeepState = 4;

    private static readonly ConcurrentDictionary<(nint Language, int ScanCode, bool IsShifted), string?> Known = new();

    public static string? Of(int scanCode, bool isShifted) {
        var language = Win32.GetKeyboardLayout(Win32.GetWindowThreadProcessId(Win32.GetForegroundWindow(), out _));
        return Known.GetOrAdd((language, scanCode, isShifted), Read);
    }

    private static string? Read((nint Language, int ScanCode, bool IsShifted) key) {
        var state = new byte[256];
        if (key.IsShifted) state[ShiftKey] = Down;
        var text = new char[4];
        var code = Win32.MapVirtualKeyEx((uint) key.ScanCode, KeyOfScanCode, key.Language);

        // Negative means an accent, which is worth showing too.
        var length = code == 0
            ? 0
            : Math.Abs(Win32.ToUnicodeEx(code, (uint) key.ScanCode, state, text, text.Length, KeepState, key.Language));
        return length == 0 || char.IsControl(text[0]) ? null : new string(text, 0, Math.Min(length, text.Length));
    }
}
