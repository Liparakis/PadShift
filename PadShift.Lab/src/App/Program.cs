using Avalonia;
using PadShift.Platform.Windows.Desktop;
using PadShift.Platform.Windows.Updates;

namespace PadShift.Lab.App;

internal static class Program {
    [STAThread]
    public static int Main(string[] arguments) {
        InstallHooks.Run();
        if (HeldButtonGuard.RunIfRequested(arguments)) return 0;
        using var instance = new SingleInstance();
        var isQuit = arguments is ["--quit"];
        var file = arguments is [FileType.OpenArgument, var path] ? Path.GetFullPath(path) : null;
        if (!instance.IsFirst) {
            if (isQuit) instance.AskToQuit();
            else if (file is null || !instance.AskToOpen(file)) instance.AskToShow();
            return 0;
        }

        if (isQuit) return 0;
        HeldButtonGuard.Start();
        return AppBuilder.Configure(() => new LabApplication(
                                 DataFolder(arguments), instance, arguments is [StartupEntry.HiddenArgument], file
                             )
                         )
                         .UseWin32()
                         // The graphics driver alone takes about 100 MB, and 300 more once the overlay was shown.
                         // Little here moves, so the processor draws it.
                         .With(new Win32PlatformOptions { RenderingMode = [Win32RenderingMode.Software] })
                         .UseSkia()
                         .UseHarfBuzz()
                         .StartWithClassicDesktopLifetime([]);
    }

    private static string DataFolder(string[] arguments) {
        return arguments is ["--data", var folder]
            ? Path.GetFullPath(folder)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PadShift Lab");
    }
}
