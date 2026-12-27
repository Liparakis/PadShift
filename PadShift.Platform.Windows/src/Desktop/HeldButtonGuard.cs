using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using PadShift.Platform.Windows.Native;

namespace PadShift.Platform.Windows.Desktop;

/// <summary>
///     Releases the mouse button if PadShift dies while holding it. This runs in a second copy of the
///     program that only waits for the first to end, so it does not depend on the code that crashed.
/// </summary>
public static class HeldButtonGuard {
    private const string Argument = "--release-guard";

    public static void Start() {
        CreateFlag().Reset();
        if (Environment.ProcessPath is not { } path) return;
        using var guard = Process.Start(
            new ProcessStartInfo(path) {
                ArgumentList = { Argument, Environment.ProcessId.ToString(CultureInfo.InvariantCulture) },
                UseShellExecute = false,
                CreateNoWindow = true
            }
        );
    }

    /// <summary>Runs the guard if this process was started as one. Returns true when it was.</summary>
    public static bool RunIfRequested(string[] arguments) {
        if (arguments is not [Argument, var id] ||
            !int.TryParse(id, CultureInfo.InvariantCulture, out var process)) return false;
        using var held = new EventWaitHandle(false, EventResetMode.ManualReset, FlagName(process));
        try {
            using var parent = Process.GetProcessById(process);
            parent.WaitForExit();
        } catch (ArgumentException) {
            // Already gone. The flag still says whether something was held.
        }

        if (held.WaitOne(0)) ReleasePrimary();
        return true;
    }

    internal static EventWaitHandle CreateFlag() {
        return new EventWaitHandle(false, EventResetMode.ManualReset, FlagName(Environment.ProcessId));
    }

    private static string FlagName(int process) {
        return $@"Local\PadShift.ButtonHeld.{process}";
    }

    private static void ReleasePrimary() {
        const uint leftUp = 0x0004;
        const uint rightUp = 0x0010;
        var flags = Win32.GetSystemMetrics(23) != 0 ? rightUp : leftUp;
        var input = new Win32.Input { Data = new Win32.InputData { Mouse = new Win32.MouseInput { Flags = flags } } };
        Win32.SendInput(1, in input, Marshal.SizeOf<Win32.Input>());
    }
}
