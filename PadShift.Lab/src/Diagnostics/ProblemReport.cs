using System.Diagnostics;
using System.Globalization;
using System.Text;
using PadShift.Core.Settings;
using PadShift.Lab.App;
using PadShift.Lab.Shell;
using PadShift.Platform.Windows.Controllers;

namespace PadShift.Lab.Diagnostics;

/// <summary>What helps to find a problem on someone else's computer, as text they can read before they send it.</summary>
/// <remarks>
///     PadShift never sends it. It holds numbers, types, and settings, and no names of apps, windows, files, profiles, or
///     people, nothing typed or said, and no identity of the controller.
/// </remarks>
internal static class ProblemReport {
    public const string FileName = "report.txt";

    public static string Write(AppWindow app) {
        var (text, session, device) = (new StringBuilder(), app.Session, app.Monitor.Device);
        using var process = Process.GetCurrentProcess();
        Line("PadShift", Edition.Version + (Edition.IsSteam ? " from Steam" : ""));
        Line("Windows", Environment.OSVersion.Version);
        Line(".NET", Environment.Version);
        Line("Processors", Environment.ProcessorCount);
        Line("Running for", $"{(DateTime.Now - process.StartTime).TotalMinutes:F0} minutes");
        Line("Memory", $"{process.PrivateMemorySize64 >> 20} MB, highest {process.PeakPagedMemorySize64 >> 20} MB");
        Line("Processor time", $"{process.TotalProcessorTime.TotalSeconds:F1} seconds");
        foreach (var screen in app.Screens.All)
            Line("Display", $"{screen.Bounds.Width} x {screen.Bounds.Height} at {screen.Scaling * 100:F0}%");
        Line("Window", $"{app.Bounds.Width:F0} x {app.Bounds.Height:F0}");
        Line("Controller", device?.Kind.Id ?? "none");
        if (device is not null) {
            Line("Connected by", device.IsWireless switch { true => "Bluetooth", false => "cable", _ => "unknown" });
            Line("It can do", device.Features);
            Line("Extra buttons", device.Extras.Count);
            Line("Battery", app.Monitor.Battery is { } battery ? $"{battery.Percent}%" : "unknown");
        }

        Line("Steam is running", SteamClient.IsRunning);
        Line("State", session.View.State);
        Line("Abilities", session.Abilities);
        Line("Voice", app.Voice?.Models.IsReady == true ? "ready" : "off");
        Line("Problems shown", app.Problems.Count);
        text.AppendLine().AppendLine("Times in ms: middle / slowest 5% / slowest");
        Line("Input to action", session.Timings.Processing.Summarize());
        Line("Choosing a target", session.Timings.Decision.Summarize());
        Line("Checking before a click", session.Timings.Verification.Summarize());
        Line("Decision to drawing", session.Timings.Highlight.Summarize());
        Line("One read of an app", session.Timings.DiscoveryCall.Summarize());
        text.AppendLine().AppendLine("Settings that are not the usual ones");
        foreach (var parameter in ParameterCatalog.All.Where(p => p.Get(session.Settings) != p.Default))
            Line(parameter.Id, parameter.Get(session.Settings));
        text.AppendLine().AppendLine("Last crash").AppendLine(CrashRecord.Read(app.Actions.Folder) ?? "none");
        return text.ToString();

        void Line(string name, object value) {
            text.AppendLine(CultureInfo.InvariantCulture, $"{name}: {value}");
        }
    }
}
