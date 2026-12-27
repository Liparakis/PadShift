using Avalonia;
using Avalonia.Controls;
using PadShift.Lab.Shell;
using PadShift.Lab.Speech;

namespace PadShift.Lab.Dialogs;

/// <summary>The download that voice needs, and how to use it afterwards.</summary>
internal sealed class VoiceDialog(AppWindow app, VoiceFeature voice) : Shell.Screen(app)
{
    private const string ModelId = "model";

    public override string Title => Texts.Of("voice.title");
    public override string FirstFocus => ModelId;

    public override void Back() => App.Open(new SettingsDialog(App, SettingsDialog.VoiceId));

    public override Control Build()
    {
        var state = voice.Models.State;
        var isBusy = state.IsPreparing || state.Progress is not null;
        var (name, icon, press) = isBusy ? (Texts.Of("voice.stop_the_download"), Icons.Close, (Action)voice.Models.Stop)
            : state.IsReady ? (Texts.Of("voice.delete_the_download"), Icons.Delete, Remove)
            : (Texts.Of("voice.download", voice.Models.MissingSize), Icons.Download, voice.Models.Download);
        var about = !voice.IsInstalled ? Texts.Of("voice.not_in_this_version")
            : state.IsPreparing ? Texts.Of("voice.getting_ready")
            : state.Progress is { } percent ? Texts.Of("voice.downloading", percent)
            : state.HasFailed ? Texts.Of("voice.the_download_failed")
            : state.IsReady ? Texts.Of("voice.give_a_button")
            : Texts.Of("voice.stays_on_this_computer");
        return Column(16,
            Column(3, Heading(Title, 28), Text(Texts.Of("voice.english_only"), 16, Theme.Quiet)),
            new Border { MinHeight = 72, Padding = new Thickness(16, 0), Child = Text(about, 18) },
            SettingRow(ModelId, name, new IconView(icon, 20) { Margin = new Thickness(0, 0, 4, 0) }, press, name));
    }

    private void Remove()
    {
        try
        {
            voice.Remove();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            App.Toast(Texts.Of("voice.still_in_use"));
        }
    }
}
