using System.ComponentModel;
using System.Diagnostics;
using Avalonia.Controls;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Names the work by others that is in PadShift, and opens where each is published.</summary>
internal sealed class CreditsDialog(AppWindow app) : Screen(app) {
    public override string Title => Texts.Of("credits.title");
    public override string FirstFocus => "licences";

    public override void Back() {
        Pages.OpenSettings(App, SettingsList.CreditsId);
    }

    public override Control Build() {
        return Column(
            16,
            Heading(Title, 34),
            Row(
                0,
                Button(
                    "licences", ButtonLook.Action, Texts.Of("credits.all_licences"),
                    () => Open(Path.Combine(AppContext.BaseDirectory, Credits.FileName))
                )
            ),
            Scroll(
                Column(
                    22, Group(Texts.Of("credits.pictures"), Credits.Pictures),
                    Group(Texts.Of("credits.voice"), Credits.Voice),
                    Group(Texts.Of("credits.libraries"), Credits.Libraries)
                ), 380
            )
        );
    }

    private StackPanel Group(string name, IReadOnlyList<Credit> credits) {
        return Column(4, [Heading(name, 18), .. credits.Select(BuildCredit)]);
    }

    private Border BuildCredit(Credit credit) {
        var by = $"{credit.Author}, {credit.Licence}";
        return SettingRow(
            "credit:" + credit.Work, credit.Work, Text(by, 15, Theme.Quiet), () => Open(credit.Address),
            $"{credit.Work}: {by}"
        );
    }

    private void Open(string what) {
        try {
            using var opened = Process.Start(new ProcessStartInfo(what) { UseShellExecute = true });
        } catch (Win32Exception e) {
            App.Toast(e.Message);
        }
    }
}
