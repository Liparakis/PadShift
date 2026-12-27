using System.Runtime.InteropServices;

namespace PadShift.Platform.Windows.Native;

/// <summary>Finds out where Windows will not let PadShift act, so that it can say so.</summary>
internal static class ProcessAccess {
    private const uint QueryLimitedInformation = 0x1000;
    private const uint TokenQuery = 0x0008;
    private const int TokenElevation = 20;
    private const uint DesktopReadObjects = 0x0001;

    [DllImport("kernel32")]
    private static extern nint OpenProcess(uint access, bool inherit, uint process);

    [DllImport("kernel32")]
    private static extern nint GetCurrentProcess();

    [DllImport("kernel32")]
    private static extern bool CloseHandle(nint handle);

    [DllImport("advapi32")]
    private static extern bool OpenProcessToken(nint process, uint access, out nint token);

    [DllImport("advapi32")]
    private static extern bool GetTokenInformation(nint token, int type, out int value, int size, out int needed);

    [DllImport("user32")]
    private static extern nint OpenInputDesktop(uint flags, bool inherit, uint access);

    [DllImport("user32")]
    private static extern bool CloseDesktop(nint desktop);

    /// <summary>False when the window belongs to an administrator process and PadShift is not one.</summary>
    public static bool CanControl(nint window) {
        if (IsElevated(GetCurrentProcess()) == true) return true;
        Win32.GetWindowThreadProcessId(window, out var id);
        var process = OpenProcess(QueryLimitedInformation, false, id);
        if (process == 0) return false;
        try {
            return IsElevated(process) == false;
        } finally {
            CloseHandle(process);
        }
    }

    /// <summary>The lock screen and elevation prompts use a separate desktop that PadShift cannot open.</summary>
    public static bool IsUserDesktopActive() {
        var desktop = OpenInputDesktop(0, false, DesktopReadObjects);
        if (desktop == 0) return false;
        CloseDesktop(desktop);
        return true;
    }

    private static bool? IsElevated(nint process) {
        if (!OpenProcessToken(process, TokenQuery, out var token)) return null;
        try {
            return GetTokenInformation(token, TokenElevation, out var elevated, sizeof(int), out _)
                ? elevated != 0
                : null;
        } finally {
            CloseHandle(token);
        }
    }
}
