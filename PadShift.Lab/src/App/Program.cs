using Avalonia;
using PadShift.Platform.Windows.Desktop;

namespace PadShift.Lab.App;

internal static class Program
{
    [STAThread]
    public static int Main(string[] arguments)
    {
        if (HeldButtonGuard.RunIfRequested(arguments)) return 0;
        using var single = new Mutex(true, @"Local\PadShift.Lab", out var isFirst);
        if (!isFirst) return 1;
        HeldButtonGuard.Start();
        return AppBuilder.Configure(() => new LabApplication(DataFolder(arguments)))
            .UsePlatformDetect()
            .StartWithClassicDesktopLifetime([]);
    }

    private static string DataFolder(string[] arguments) =>
        arguments is ["--data", var folder]
            ? Path.GetFullPath(folder)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PadShift Lab");
}
