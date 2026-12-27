using System.ComponentModel;
using System.Diagnostics;
using Avalonia.Controls;
using PadShift.Lab.Shell;
using PadShift.Lab.Storage;

namespace PadShift.Lab.Dialogs;

/// <summary>Which language PadShift speaks, and where to add one.</summary>
internal sealed class LanguageDialog(AppWindow app, LanguageShelf languages) : Screen(app) {
    private const string Prefix = "language:";

    public override string Title => Texts.Of("language.title");
    public override string FirstFocus => Prefix + Texts.Current.Id;

    public override void Back() {
        App.Open(new SettingsDialog(App, SettingsDialog.LanguageId));
    }

    public override Control Build() {
        return Column(
            16,
            Heading(Title, 28),
            new ScrollViewer { MaxHeight = 380, Content = Column(4, [.. languages.All.Select(BuildLanguage)]) },
            Text(Texts.Of("language.how_to_add"), 16, Theme.Quiet),
            Row(
                12,
                Button("translate", ButtonLook.Action, Texts.Of("language.translate"), Translate),
                Button("again", ButtonLook.Action, Texts.Of("language.look_again"), LookAgain),
                Button("done", ButtonLook.Action, Texts.Of("common.done"), Back)
            )
        );
    }

    private ActionButton BuildLanguage(Language language) {
        // Half a translation is still useful, but it should not come as a surprise.
        var name = language.Left == 0 ? language.Name : Texts.Of("language.unfinished", language.Name, language.Left);
        return Choice(
            Prefix + language.Id, name, language.Id == Texts.Current.Id, () => {
                languages.Use(language);
                ShowProblems();
            }, name
        );
    }

    private void Translate() {
        try {
            using var folder = Process.Start(
                new ProcessStartInfo(languages.PrepareTranslation()) { UseShellExecute = true }
            );
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or Win32Exception) {
            App.Toast(Texts.Of("language.no_folder", e.Message));
        }
    }

    private void LookAgain() {
        languages.Reload();
        ShowProblems();
    }

    private void ShowProblems() {
        App.Draw();
        if (languages.Problems.Count > 0) App.Toast(languages.Problems[^1]);
    }
}
