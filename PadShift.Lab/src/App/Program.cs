using Avalonia;
using PadShift.Platform.Windows.Desktop;
using PadShift.Platform.Windows.Updates;

namespace PadShift.Lab.App;

internal static class Program
{
    [STAThread]
    public static int Main(string[] arguments)
    {
        InstallHooks.Run();
        if (HeldButtonGuard.RunIfRequested(arguments)) return 0;
        using var instance = new SingleInstance();
        var isQuit = arguments is ["--quit"];
        if (!instance.IsFirst)
        {
            if (isQuit) instance.AskToQuit();
            else instance.AskToShow();
            return 0;
        }

        if (isQuit) return 0;
        HeldButtonGuard.Start();
        return AppBuilder.Configure(() => new LabApplication(DataFolder(arguments), instance, arguments is [StartupEntry.HiddenArgument]))
            .UseWin32()
            .UseSkia()
            .UseHarfBuzz()
            .StartWithClassicDesktopLifetime([]);
    }

    private static string DataFolder(string[] arguments) =>
        arguments is ["--data", var folder]
            ? Path.GetFullPath(folder)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PadShift Lab");
}
