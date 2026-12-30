using Microsoft.Win32;

namespace PadShift.Platform.Windows.Desktop;

/// <summary>Whether this copy of PadShift starts when the user signs in. Needs no administrator rights.</summary>
/// <remarks>
///     https://learn.microsoft.com/windows/win32/setupapi/run-and-runonce-registry-keys. The user can also turn it
///     off in the Task Manager, which this does not see.
/// </remarks>
public static class StartupEntry {
    /// <summary>Starts PadShift without showing its window.</summary>
    public const string HiddenArgument = "--hidden";

    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "PadShift";

    private static string Command => $"\"{Environment.ProcessPath}\" {HiddenArgument}";

    /// <summary>Points it at this program, if it is on for an older one that had another name.</summary>
    /// <exception cref="UnauthorizedAccessException">Windows does not allow it.</exception>
    public static void Renew() {
        using var key = Registry.CurrentUser.OpenSubKey(Key, true);
        if (key?.GetValue(Name) is string command && command != Command) key.SetValue(Name, Command);
    }

    /// <exception cref="UnauthorizedAccessException">Windows does not allow it.</exception>
    public static bool IsOn {
        get {
            using var key = Registry.CurrentUser.OpenSubKey(Key);
            return key?.GetValue(Name) as string == Command;
        }
        set {
            using var key = Registry.CurrentUser.CreateSubKey(Key);
            if (value) key.SetValue(Name, Command);
            else key.DeleteValue(Name, false);
        }
    }
}
