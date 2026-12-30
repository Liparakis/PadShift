using Avalonia;
using Avalonia.Rendering.Composition;
using PadShift.Lab.Storage;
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
            : (DataFolder.Usual, true);
        var isNew = !Directory.Exists(folder);
        try {
            Directory.CreateDirectory(folder);
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            // Nothing else could show it yet, and ending without a word looks broken.
            PlainMessage.Show("PadShift", $"PadShift cannot use its folder, so it did not start.\n\n{folder}");
            return 1;
        }

        CrashRecord.Keep(folder);
        HeldButtonGuard.Start(isUsual);
        var isBack = arguments is [HeldButtonGuard.AfterCrashArgument];
        return AppBuilder.Configure(() => new LabApplication(
                                 folder, instance, isBack || arguments is [StartupEntry.HiddenArgument], file, isBack, isNew
                             )
                         )
                         .UseWin32()
                         // The graphics driver alone takes about 100 MB, and 300 more once the overlay was shown.
                         // Little here moves, so the processor draws it.
                         .With(new Win32PlatformOptions { RenderingMode = [Win32RenderingMode.Software] })
                         // What moves in two corners is drawn as two small areas. Otherwise it is all between them.
                         .With(new CompositionOptions { UseRegionDirtyRectClipping = true })
                         .UseSkia()
                         .UseHarfBuzz()
                         .StartWithClassicDesktopLifetime([]);
    }
}
