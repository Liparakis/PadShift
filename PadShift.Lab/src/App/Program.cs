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
        var (folder, isUsual) = arguments is ["--data", var other]
            ? (Path.GetFullPath(other), false)
            : (Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PadShift Lab"), true);
        CrashRecord.Keep(folder);
        HeldButtonGuard.Start(isUsual);
        var isBack = arguments is [HeldButtonGuard.AfterCrashArgument];
        return AppBuilder.Configure(() => new LabApplication(
                                 folder, instance, isBack || arguments is [StartupEntry.HiddenArgument], file, isBack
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
}
