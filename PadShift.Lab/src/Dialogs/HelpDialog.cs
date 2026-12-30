using System.ComponentModel;
using System.Diagnostics;
using Avalonia.Controls;
using PadShift.Lab.Diagnostics;
using PadShift.Lab.Shell;
using PadShift.Lab.Storage;

namespace PadShift.Lab.Dialogs;

/// <summary>What to do when something does not work.</summary>
internal sealed class HelpDialog(AppWindow app) : Screen(app) {
    public override string Title => Texts.Of("help.title");
    public override string FirstFocus => "clash";

    public override Control Build() {
        var rows = Column(
            0, Entry("clash", Texts.Of("clash.setting"), () => App.Open(new ClashDialog(App))),
            Entry("report", Texts.Of("report.title"), ShowReport), Entry("files", Texts.Of("files.title"), OpenFiles)
        );
        if (App.Runner is { Running: > 0 and var running } runner)
            rows.Children.Add(
                Entry(
                    "scripts", Texts.Of("scripts.stop", running), () => {
                        runner.StopScripts();
                        App.Draw(FirstFocus);
                    }
                )
            );
        return Column(
            16, Column(3, Heading(Title, 34), Text(Texts.Of("report.about"), 16, Theme.Quiet)), rows
        );
    }

    private Border Entry(string id, string name, Action press) {
        return SettingRow(id, name, new IconView(Icons.Onward, 20), press, name);
    }

    // In Notepad, so everything in it can be read before it is sent to anyone.
    private void ShowReport() {
        var file = Path.Combine(App.Actions.Folder, ProblemReport.FileName);
        try {
            LabFolder.WriteSafely(file, ProblemReport.Write(App));
            using var editor = Process.Start(new ProcessStartInfo("notepad.exe") { ArgumentList = { file } });
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or Win32Exception) {
            App.Toast(Texts.Of("rest.not_saved"));
        }
    }

    private void OpenFiles() {
        try {
            using var folder = Process.Start(new ProcessStartInfo(App.Actions.Folder) { UseShellExecute = true });
        } catch (Win32Exception) {
            App.Toast(App.Actions.Folder);
        }
    }
}
