using Microsoft.Win32;
using PadShift.Platform.Windows.Native;

namespace PadShift.Platform.Windows.Desktop;

/// <summary>Lets Windows open <c>.padshift</c> files with PadShift, for this user only. Needs no administrator
/// rights.</summary>
/// <remarks>https://learn.microsoft.com/windows/win32/shell/fa-file-types</remarks>
public static class FileType {
    /// <summary>Comes before the path of the file that Windows opens.</summary>
    public const string OpenArgument = "--open";

    private const string Classes = @"Software\Classes";
    private const string Extension = ".padshift";
    private const string Name = "PadShift.FrontPage";

    /// <summary>Registers this copy of PadShift. Doing it again changes nothing.</summary>
    /// <exception cref="UnauthorizedAccessException">Windows does not allow it.</exception>
    public static void Register() {
        using (var classes = Registry.CurrentUser.CreateSubKey(Classes)) Register(classes, Environment.ProcessPath!);
        Win32.FileTypesChanged();
    }

    /// <summary>Takes away what <see cref="Register()" /> wrote.</summary>
    /// <exception cref="UnauthorizedAccessException">Windows does not allow it.</exception>
    public static void Remove() {
        using (var classes = Registry.CurrentUser.CreateSubKey(Classes)) Remove(classes);
        Win32.FileTypesChanged();
    }

    internal static void Register(RegistryKey classes, string program) {
        using var type = classes.CreateSubKey(Name);
        type.SetValue(null, "PadShift front page");
        using var icon = type.CreateSubKey("DefaultIcon");
        icon.SetValue(null, $"\"{program}\",0");
        using var command = type.CreateSubKey(@"shell\open\command");
        command.SetValue(null, $"\"{program}\" {OpenArgument} \"%1\"");
        using var extension = classes.CreateSubKey(Extension);
        extension.SetValue(null, Name);
    }

    internal static void Remove(RegistryKey classes) {
        classes.DeleteSubKeyTree(Name, false);
        using var extension = classes.OpenSubKey(Extension, true);
        // Another program can have taken it since.
        if (extension?.GetValue(null) as string == Name) extension.DeleteValue("");
    }
}
