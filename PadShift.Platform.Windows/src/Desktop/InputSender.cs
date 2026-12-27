using System.Numerics;
using System.Runtime.InteropServices;
using PadShift.Core.Session;
using PadShift.Platform.Windows.Native;

namespace PadShift.Platform.Windows.Desktop;

/// <summary>
///     Sends mouse and keyboard input. Keys are always sent as a complete press, in one call, so only
///     the primary mouse button can ever be held. Input thread only.
/// </summary>
internal sealed class InputSender : IDisposable {
    private const uint MouseType = 0;
    private const uint KeyType = 1;
    private const uint KeyUp = 2;
    private const uint ExtendedKey = 1;
    private const uint UnicodeKey = 4;
    private const uint ScanCodeKey = 8;
    private const ushort ShiftScanCode = 0x2A;
    private const int SwappedButtonsMetric = 23;

    private const ushort Control = 0x11,
        Shift = 0x10,
        Alt = 0x12,
        Tab = 0x09,
        Windows = 0x5B,
        Escape = 0x1B,
        Left = 0x25,
        Up = 0x26,
        Right = 0x27,
        Down = 0x28;

    private static readonly Dictionary<DesktopKey, ushort[]> Keys = new() {
        [DesktopKey.Escape] = [Escape],
        [DesktopKey.Up] = [Up], [DesktopKey.Down] = [Down], [DesktopKey.Left] = [Left], [DesktopKey.Right] = [Right],
        [DesktopKey.PreviousTab] = [Control, Shift, Tab],
        [DesktopKey.NextTab] = [Control, Tab],
        [DesktopKey.StartMenu] = [Windows],
        [DesktopKey.SwitchWindows] = [Windows, Tab],
        [DesktopKey.LastWindow] = [Alt, Tab],
        [DesktopKey.Backspace] = [0x08], [DesktopKey.Delete] = [0x2E], [DesktopKey.Enter] = [0x0D],
        [DesktopKey.Space] = [0x20],
        [DesktopKey.NextLanguage] = [Windows, 0x20],
        [DesktopKey.SelectLeft] = [Shift, Left], [DesktopKey.SelectRight] = [Shift, Right],
        [DesktopKey.SelectUp] = [Shift, Up], [DesktopKey.SelectDown] = [Shift, Down],
        [DesktopKey.SelectWordLeft] = [Control, Shift, Left], [DesktopKey.SelectWordRight] = [Control, Shift, Right],
        [DesktopKey.VolumeUp] = [0xAF], [DesktopKey.VolumeDown] = [0xAE], [DesktopKey.Mute] = [0xAD],
        [DesktopKey.PlayPause] = [0xB3], [DesktopKey.NextTrack] = [0xB0], [DesktopKey.PreviousTrack] = [0xB1],
        [DesktopKey.ShowDesktop] = [Windows, 'D'], [DesktopKey.Screenshot] = [Windows, 0x2C],
        [DesktopKey.Copy] = [Control, 'C'], [DesktopKey.Cut] = [Control, 'X'], [DesktopKey.Paste] = [Control, 'V'],
        [DesktopKey.Undo] = [Control, 'Z'], [DesktopKey.Redo] = [Control, 'Y'], [DesktopKey.SelectAll] = [Control, 'A'],
        [DesktopKey.Find] = [Control, 'F'],
        [DesktopKey.NewTab] = [Control, 'T'], [DesktopKey.CloseTab] = [Control, 'W'],
        [DesktopKey.ReopenTab] = [Control, Shift, 'T'],
        [DesktopKey.Refresh] = [0x74], [DesktopKey.FullScreen] = [0x7A], [DesktopKey.ZoomIn] = [Control, 0xBB],
        [DesktopKey.ZoomOut] = [Control, 0xBD]
    };

    // Control+Tab can go back and forth between the last two tabs here, which is a setting in some. These follow the
    // order on screen.
    private static readonly HashSet<string> TabsInOrder =
        ["chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "code"];

    private static readonly ushort[] PreviousInOrder = [Control, 0x21], NextInOrder = [Control, 0x22];

    private readonly EventWaitHandle _heldFlag = HeldButtonGuard.CreateFlag();
    private bool _releaseFailed;

    public void Dispose() {
        _heldFlag.Dispose();
    }

    /// <param name="app">The app in front. See <see cref="AppWindows" />.</param>
    public void PressKey(DesktopKey key, string? app) {
        PressKeys(
            key switch {
                DesktopKey.NextTab when app is not null && TabsInOrder.Contains(app) => NextInOrder,
                DesktopKey.PreviousTab when app is not null && TabsInOrder.Contains(app) => PreviousInOrder,
                _ => Keys[key]
            }
        );
    }

    /// <summary>Presses keys together and lets go of them again, all in one call.</summary>
    public void PressKeys(ushort[] keys) {
        var inputs = new Win32.Input[keys.Length * 2];
        for (var i = 0; i < keys.Length; i++) (inputs[i], inputs[^(i + 1)]) = (Key(keys[i], 0), Key(keys[i], KeyUp));
        Send(inputs);
    }

    /// <summary>Presses the key at a place of a real keyboard. Everything goes in one call, so Shift cannot stay held.</summary>
    public void TypeKey(int scanCode, bool isShifted) {
        var key = (ushort) scanCode;
        if (isShifted) {
            Send(
                Raw(ShiftScanCode, ScanCodeKey), Raw(key, ScanCodeKey), Raw(key, ScanCodeKey | KeyUp),
                Raw(ShiftScanCode, ScanCodeKey | KeyUp)
            );
        } else Send(Raw(key, ScanCodeKey), Raw(key, ScanCodeKey | KeyUp));
    }

    public void TypeText(string text) {
        Send(
            text.SelectMany(c => (Win32.Input[]) [Raw(c, UnicodeKey), Raw(c, UnicodeKey | KeyUp)]).ToArray()
        );
    }

    public void MovePointer(Vector2 position) {
        const uint moveAbsoluteOnAllDisplays = 0x0001 | 0x8000 | 0x4000;
        var (left, top) = (Win32.GetSystemMetrics(76), Win32.GetSystemMetrics(77));
        var (width, height) = (Win32.GetSystemMetrics(78), Win32.GetSystemMetrics(79));
        Send(
            Mouse(
                moveAbsoluteOnAllDisplays, 0, Scale((int) position.X - left, width),
                Scale((int) position.Y - top, height)
            )
        );

        // Windows divides the desktop into 65536 steps. Aiming at the middle of a pixel avoids rounding to its
        // neighbor.
        static int Scale(int offset, int size) {
            return (int) ((offset * 65536L + 32768) / Math.Max(1, size));
        }
    }

    public void SetButton(PointerButton button, bool down) {
        if (button == PointerButton.Back) {
            const uint sideButton = 0x0080;
            Send(Mouse(down ? sideButton : sideButton << 1, 1));
            return;
        }

        // Input is sent as physical buttons, so left-handed setups need them exchanged.
        var swapped = Win32.GetSystemMetrics(SwappedButtonsMetric) != 0;
        var pressFlag = button switch {
            PointerButton.Middle => 0x0020u,
            PointerButton.Primary => swapped ? 0x0008u : 0x0002u,
            _ => swapped ? 0x0002u : 0x0008u
        };
        var isPrimary = button == PointerButton.Primary;

        // Raised first, so the guard knows even if this process dies right after the press.
        if (isPrimary && down) _heldFlag.Set();
        var sent = Send(Mouse(down ? pressFlag : pressFlag << 1));
        if (!isPrimary || down) return;
        _releaseFailed = !sent;
        if (sent) _heldFlag.Reset();
    }

    /// <summary>Windows refuses input on the lock screen. A refused release is sent again until it works.</summary>
    public void RetryRelease() {
        if (_releaseFailed) SetButton(PointerButton.Primary, false);
    }

    public void Scroll(int vertical, int horizontal) {
        const uint wheel = 0x0800;
        const uint horizontalWheel = 0x1000;
        if (vertical != 0) Send(Mouse(wheel, -vertical));
        if (horizontal != 0) Send(Mouse(horizontalWheel, horizontal));
    }

    // A span, so moving and scrolling many times a second create nothing.
    private static bool Send(params ReadOnlySpan<Win32.Input> inputs) {
        return Win32.SendInput(
                   (uint) inputs.Length, in MemoryMarshal.GetReference(inputs), Marshal.SizeOf<Win32.Input>()
               ) ==
               inputs.Length;
    }

    private static Win32.Input Mouse(uint flags, int data = 0, int x = 0, int y = 0) {
        return new Win32.Input {
            Type = MouseType,
            Data = new Win32.InputData { Mouse = new Win32.MouseInput { Flags = flags, Data = data, X = x, Y = y } }
        };
    }

    private static Win32.Input Raw(ushort code, uint flags) {
        return new Win32.Input {
            Type = KeyType, Data = new Win32.InputData { Key = new Win32.KeyInput { Scan = code, Flags = flags } }
        };
    }

    // Keys that a full keyboard has twice, or only on newer ones. Without the flag Windows takes them for the number
    // pad.
    private static bool IsExtended(ushort key) {
        return key is Windows or (>= 0x21 and <= 0x28) or (>= 0x2C and <= 0x2E) or (>= 0xA6 and <= 0xB7);
    }

    private static Win32.Input Key(ushort key, uint flags) {
        return new Win32.Input {
            Type = KeyType,
            Data = new Win32.InputData {
                Key = new Win32.KeyInput { Key = key, Flags = flags | (IsExtended(key) ? ExtendedKey : 0) }
            }
        };
    }
}
