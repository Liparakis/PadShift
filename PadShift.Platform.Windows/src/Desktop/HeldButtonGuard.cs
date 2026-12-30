using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using PadShift.Platform.Windows.Native;

namespace PadShift.Platform.Windows.Desktop;

/// <summary>
///     Releases the mouse button if PadShift dies while holding it, and starts PadShift again after a crash, since the
///     controller may be all the user has at hand. This runs in a second copy of the program that only waits for the
///     first to end, so it does not depend on the code that crashed.
/// </summary>
public static class HeldButtonGuard {
    /// <summary>PadShift is started with this after a crash.</summary>
    public const string AfterCrashArgument = "--after-crash";

    private const string Argument = "--release-guard", RestartArgument = "--restart";

    // One that crashes right after its start would do so again without end.
    private static readonly TimeSpan ShortestRun = TimeSpan.FromMinutes(1);

    // One that ends at once each time, for example because a virus scanner ends it, must not be started forever.
    private const int MostStarts = 4;

    /// <param name="startsAgain">Whether PadShift comes back after a crash.</param>
    public static void Start(bool startsAgain) {
        CreateFlag().Reset();
        Watch(startsAgain, MostStarts);
    }

    // The guard must not be the one thing that nobody guards, so another takes over when it ends first.
    private static void Watch(bool startsAgain, int starts) {
        if (starts == 0 || StartOne(startsAgain) is not { } guard) return;
        guard.EnableRaisingEvents = true;
        guard.Exited += (_, _) => {
            guard.Dispose();
            Watch(startsAgain, starts - 1);
        };
    }

    private static Process? StartOne(bool startsAgain) {
        if (Environment.ProcessPath is not { } path) return null;
        try {
            return Process.Start(
                new ProcessStartInfo(path) {
                    ArgumentList = {
                        Argument, Environment.ProcessId.ToString(CultureInfo.InvariantCulture),
                        startsAgain ? RestartArgument : ""
                    },
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            );
        } catch (Win32Exception) {
            // A virus scanner can forbid it. PadShift without its guard is better than a crash because of it.
            return null;
        }
    }

    /// <summary>Runs the guard if this process was started as one. Returns true when it was.</summary>
    public static bool RunIfRequested(string[] arguments) {
        if (arguments is not [Argument, var id, var restart] ||
            !int.TryParse(id, CultureInfo.InvariantCulture, out var process)) return false;
        using var held = new EventWaitHandle(false, EventResetMode.ManualReset, FlagName(process));
        var startsAgain = false;
        try {
            using var parent = Process.GetProcessById(process);
            // Without a handle from before the end, Windows forgets how it ended.
            _ = parent.SafeHandle;
            parent.WaitForExit();
            startsAgain = restart == RestartArgument && HasCrashed(parent.ExitCode, parent.ExitTime - parent.StartTime);
        } catch (ArgumentException) {
            // Already gone. The flag still says whether something was held.
        }

        if (held.WaitOne(0)) ReleasePrimary();
        if (startsAgain && Environment.ProcessPath is { } path)
            using (Process.Start(new ProcessStartInfo(path, [AfterCrashArgument]) { UseShellExecute = false })) { }

        return true;
    }

    /// <summary>Whether PadShift crashed after it had worked for a while.</summary>
    /// <remarks>
    ///     A crash ends with an error of Windows, which has the highest bit set. Quitting gives 0, the Task Manager 1,
    ///     tools such as Stop-Process -1, and signing out 0x40010004.
    ///     https://learn.microsoft.com/openspecs/windows_protocols/ms-erref
    /// </remarks>
    internal static bool HasCrashed(int exitCode, TimeSpan run) {
        return exitCode is < 0 and not -1 && run >= ShortestRun;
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
