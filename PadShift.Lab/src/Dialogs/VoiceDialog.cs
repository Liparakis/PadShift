using Avalonia;
using Avalonia.Controls;
using PadShift.Core.Session;
using PadShift.Lab.Shell;
using PadShift.Lab.Speech;

namespace PadShift.Lab.Dialogs;

/// <summary>Which language the user speaks, and the download it needs.</summary>
internal sealed class VoiceDialog(AppWindow app, VoiceFeature voice) : Shell.Screen(app)
{
    private const string LanguageId = "language", ModelId = "model";
    private static readonly string[] Names = [.. VoiceFeature.Languages.Select(l => l.Name)];
    private SegmentView? _languages;

    public override string Title => Texts.Of("voice.title");
    public override string FirstFocus => LanguageId;

    private int Used => Array.FindIndex(VoiceFeature.Languages, l => l.Id == voice.Language);

    public override void Back() => App.Open(new SettingsDialog(App, SettingsDialog.VoiceId));

    public override bool Handle(AppCommand command, string focus)
    {
        if (command is not (AppCommand.Left or AppCommand.Right)) return false;
        // One list, so left and right never leave a row.
        var next = Used + (command == AppCommand.Right ? 1 : -1);
        if (focus == LanguageId && next >= 0 && next < Names.Length) Use(next);
        return true;
    }

    public override Control Build()
    {
        _languages ??= new SegmentView(Names, Used, Use);
        (_languages.Parent as Panel)?.Children.Remove(_languages);
        _languages.Show(Used, Theme, App.PrefersStillness);
        var state = voice.Models.StateOf(voice.Language);
        var size = voice.Models.SizeOf(voice.Language);
        var (name, press) = state switch
        {
            { Progress: not null } => (Texts.Of("voice.stop_the_download"), (Action)voice.Models.Stop),
            { IsReady: true } => (Texts.Of("voice.delete_the_download"), Remove),
            _ => (Texts.Of("voice.download", size), () => voice.Models.Download(voice.Language)),
        };
        var about = !voice.IsInstalled ? Texts.Of("voice.not_in_this_version")
            : state.Progress is { } percent ? Texts.Of("voice.downloading", percent)
            : state.HasFailed ? Texts.Of("voice.the_download_failed")
            : state.IsReady ? Texts.Of("voice.give_a_button")
            : Texts.Of("voice.stays_on_this_computer");
        var needs = Texts.Of(voice.Language == "en" ? "voice.needs_memory" : "voice.needs_a_graphics_card");
        return Column(16,
            Column(3, Heading(Title, 28), Text(needs, 16, Theme.Quiet)),
            SettingRow(LanguageId, Texts.Of("voice.i_speak"), _languages, () => Use((Used + 1) % Names.Length), Texts.Of("voice.i_speak") + ": " + Names[Used]),
            new Border { MinHeight = 72, Padding = new Thickness(16, 0), Child = Text(about, 18) },
            SettingRow(ModelId, name, new IconView(state.Progress is not null ? Icons.Close : state.IsReady ? Icons.Delete : Icons.Download, 20) { Margin = new Thickness(0, 0, 4, 0) }, press, name));
    }

    private void Use(int index)
    {
        try
        {
            voice.Use(VoiceFeature.Languages[index].Id);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            App.Toast(Texts.Of("voice.the_language_was_not_saved"));
        }

        App.Draw();
    }

    private void Remove()
    {
        try
        {
            voice.Models.Remove(voice.Language);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            App.Toast(Texts.Of("voice.still_in_use"));
        }
    }
}
