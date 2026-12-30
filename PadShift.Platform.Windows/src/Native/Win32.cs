using System.Diagnostics;
using System.Runtime.InteropServices;
using PadShift.Core.Geometry;

namespace PadShift.Platform.Windows.Native;

/// <summary>Windows functions used by this package. None of them waits for another process unless noted.</summary>
internal static class Win32 {
    public delegate bool EnumWindowsCallback(nint window, nint parameter);

    public const long WsCaption = 0xC00000;
    public const int GwlExStyle = -20;
    public const int GwlStyle = -16;
    public const long WsExTransparent = 0x20;
    public const long WsExToolWindow = 0x80;
    public const long WsExLayered = 0x80000;
    public const long WsExNoActivate = 0x8000000;
    public const long WsMaximize = 0x01000000;
    public const uint GaRoot = 2;
    public const uint GaRootOwner = 3;

    private const int LongestTitle = 256;

    /// <summary>Tells Windows to read again which program opens which files.</summary>
    public static void FileTypesChanged() {
        const int associationsChanged = 0x08000000;
        SHChangeNotify(associationsChanged, 0, 0, 0);
    }

    [DllImport("shell32")]
    private static extern void SHChangeNotify(int what, uint flags, nint first, nint second);

    [DllImport("shell32", CharSet = CharSet.Unicode, EntryPoint = "Shell_NotifyIconW")]
    public static extern bool ShellNotifyIcon(uint action, ref NotifyIconData data);

    [DllImport("user32", CharSet = CharSet.Unicode, EntryPoint = "RegisterWindowMessageW")]
    public static extern uint RegisterWindowMessage(string name);

    [DllImport("user32")]
    public static extern nint CreateIconFromResourceEx(
        byte[] data,
        uint size,
        bool isIcon,
        uint version,
        int width,
        int height,
        uint flags
    );

    [DllImport("user32")]
    public static extern bool DestroyIcon(nint icon);

    [DllImport("user32")]
    public static extern bool EnumWindows(EnumWindowsCallback callback, nint parameter);

    [DllImport("user32")]
    public static extern bool IsWindowVisible(nint window);

    [DllImport("user32")]
    public static extern bool IsIconic(nint window);

    [DllImport("user32")]
    public static extern bool IsWindow(nint window);

    [DllImport("user32")]
    public static extern bool GetWindowRect(nint window, out Rect rect);

    [DllImport("user32", EntryPoint = "GetWindowLongPtrW")]
    public static extern nint GetWindowLongPtr(nint window, int index);

    [DllImport("user32", EntryPoint = "SetWindowLongPtrW")]
    public static extern nint SetWindowLongPtr(nint window, int index, nint value);

    [DllImport("user32")]
    public static extern bool GetLayeredWindowAttributes(nint window, out uint key, out byte alpha, out uint flags);

    [DllImport("user32")]
    public static extern nint GetAncestor(nint window, uint flags);

    [DllImport("user32")]
    public static extern nint GetForegroundWindow();

    [DllImport("user32")]
    public static extern bool SetForegroundWindow(nint window);

    [DllImport("user32")]
    public static extern nint GetShellWindow();

    [DllImport("user32", CharSet = CharSet.Unicode, EntryPoint = "FindWindowExW")]
    public static extern nint FindWindowEx(nint parent, nint after, string type, string? title);

    [DllImport("user32")]
    public static extern nint WindowFromPoint(Point point);

    [DllImport("user32")]
    public static extern uint GetWindowThreadProcessId(nint window, out uint process);

    [DllImport("user32", CharSet = CharSet.Unicode, EntryPoint = "GetClassNameW")]
    public static extern unsafe int GetClassName(nint window, char* text, int capacity);

    // Reads the title Windows stores for another process's window. It does not send that window a message.
    [DllImport("user32", CharSet = CharSet.Unicode, EntryPoint = "GetWindowTextW")]
    public static extern unsafe int GetWindowText(nint window, char* text, int capacity);

    [DllImport("user32")]
    public static extern bool GetCursorPos(out Point point);

    [DllImport("user32")]
    public static extern int GetSystemMetrics(int index);

    [DllImport("user32", SetLastError = true)]
    public static extern uint SendInput(uint count, in Input inputs, int size);

    [DllImport("user32")]
    public static extern short GetAsyncKeyState(int key);

    [DllImport("user32")]
    public static extern nint GetKeyboardLayout(uint thread);

    [DllImport("user32", EntryPoint = "MapVirtualKeyExW")]
    public static extern uint MapVirtualKeyEx(uint code, uint type, nint layout);

    [DllImport("user32", CharSet = CharSet.Unicode)]
    public static extern int ToUnicodeEx(
        uint key,
        uint scan,
        byte[] state,
        char[] text,
        int capacity,
        uint flags,
        nint layout
    );

    [DllImport("user32")]
    public static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [DllImport("user32", CharSet = CharSet.Unicode, EntryPoint = "CreateWindowExW", SetLastError = true)]
    public static extern nint CreateWindowEx(
        uint exStyle,
        string className,
        string title,
        uint style,
        int x,
        int y,
        int width,
        int height,
        nint parent,
        nint menu,
        nint instance,
        nint parameter
    );

    [DllImport("user32", CharSet = CharSet.Unicode, EntryPoint = "RegisterClassW", SetLastError = true)]
    public static extern ushort RegisterClass(in WindowClass type);

    [DllImport("gdi32")]
    public static extern nint GetStockObject(int index);

    [DllImport("user32")]
    public static extern bool DestroyWindow(nint window);

    [DllImport("user32")]
    public static extern bool SetLayeredWindowAttributes(nint window, uint colorKey, byte opacity, uint flags);

    [DllImport("user32")]
    public static extern bool ShowWindowAsync(nint window, int command);

    [DllImport("user32")]
    public static extern bool PostMessageW(nint window, uint message, nint wParam, nint lParam);

    [DllImport("user32", CharSet = CharSet.Unicode)]
    public static extern int MessageBoxW(nint owner, string text, string title, uint type);

    // Waits for the target window. Only the impact measurement uses it.
    [DllImport("user32")]
    public static extern nint SendMessageTimeoutW(
        nint window,
        uint message,
        nint wParam,
        nint lParam,
        uint flags,
        uint timeout,
        out nint result
    );

    [DllImport("user32")]
    public static extern nint MonitorFromPoint(Point point, uint flags);

    [DllImport("user32")]
    public static extern nint MonitorFromWindow(nint window, uint flags);

    [DllImport("user32", EntryPoint = "GetMonitorInfoW")]
    public static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);

    [DllImport("user32")]
    public static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);

    [DllImport("user32")]
    public static extern bool UnregisterHotKey(nint window, int id);

    [DllImport("user32", EntryPoint = "GetMessageW")]
    public static extern int GetMessage(out Message message, nint window, uint first, uint last);

    [DllImport("user32", EntryPoint = "PostThreadMessageW")]
    public static extern bool PostThreadMessage(uint thread, uint message, nint wParam, nint lParam);

    [DllImport("kernel32")]
    public static extern uint GetCurrentThreadId();

    [DllImport("dwmapi")]
    public static extern int DwmGetWindowAttribute(nint window, int attribute, out Rect value, int size);

    [DllImport("dwmapi")]
    public static extern int DwmGetWindowAttribute(nint window, int attribute, out int value, int size);

    [DllImport("shell32")]
    public static extern int SHQueryUserNotificationState(out int state);

    [DllImport("winmm", EntryPoint = "PlaySoundW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool PlaySound(nint sound, nint module, uint flags);

    [DllImport("winmm")]
    public static extern uint timeBeginPeriod(uint milliseconds);

    [DllImport("winmm")]
    public static extern uint timeEndPeriod(uint milliseconds);

    /// <summary>The visible frame. Falls back to the window rectangle, which includes an invisible border.</summary>
    public static PixelRect FrameBounds(nint window) {
        const int extendedFrameBounds = 9;
        if (DwmGetWindowAttribute(window, extendedFrameBounds, out Rect frame, Marshal.SizeOf<Rect>()) == 0)
            return frame.ToPixelRect();
        return GetWindowRect(window, out frame) ? frame.ToPixelRect() : default;
    }

    public static unsafe string ClassName(nint window) {
        const int longest = 128;
        var text = stackalloc char[longest];
        return new string(text, 0, GetClassName(window, text, longest));
    }

    public static unsafe string Title(nint window) {
        var text = stackalloc char[LongestTitle];
        return new string(text, 0, GetWindowText(window, text, LongestTitle));
    }

    /// <summary>Tells titles apart without keeping them. Another number each time PadShift starts.</summary>
    public static unsafe int TitleHash(nint window) {
        var text = stackalloc char[LongestTitle];
        return string.GetHashCode(new ReadOnlySpan<char>(text, GetWindowText(window, text, LongestTitle)));
    }

    public static string ProcessName(uint process) {
        try {
            using var found = Process.GetProcessById((int) process);
            return found.ProcessName.ToLowerInvariant();
        } catch (Exception e) when (e is ArgumentException or InvalidOperationException) {
            return "unknown";
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Rect {
        public int Left, Top, Right, Bottom;

        public readonly PixelRect ToPixelRect() {
            return new PixelRect(Left, Top, Right, Bottom);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Point {
        public int X, Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Message {
        public nint Window;
        public uint Id;
        public nint WParam, LParam;
        public uint Time;
        public Point Position;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct WindowClass {
        public uint Style;
        public nint Procedure;
        public int ClassExtra, WindowExtra;
        public nint Instance, Icon, Cursor, Background;
        public string? Menu;
        public string Name;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MonitorInfo {
        public int Size;
        public Rect Monitor, Work;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MouseInput {
        public int X, Y;
        public int Data;
        public uint Flags, Time;
        public nuint Extra;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct KeyInput {
        public ushort Key, Scan;
        public uint Flags, Time;
        public nuint Extra;
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct InputData {
        [FieldOffset(0)] public MouseInput Mouse;
        [FieldOffset(0)] public KeyInput Key;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Input {
        public uint Type;
        public InputData Data;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct NotifyIconData {
        public uint Size;
        public nint Window;
        public uint Id, Flags, Message;
        public nint Icon;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Tip;

        public uint State, StateMask;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string? Info;

        public uint Version;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string? InfoTitle;

        public uint InfoFlags;
        public Guid Item;
        public nint BalloonIcon;
    }
}
