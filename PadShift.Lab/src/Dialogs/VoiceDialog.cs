using Avalonia;
using Avalonia.Controls;
using PadShift.Lab.Shell;
using PadShift.Lab.Speech;

namespace PadShift.Lab.Dialogs;

/// <summary>The download that voice needs, and how to use it afterwards.</summary>
internal sealed class VoiceDialog : Shell.Screen {
    private const string ModelId = "model", ProcessorId = "processor", CardPrefix = "card:", DeleteId = "delete";
    private readonly VoiceFeature _voice;

    public VoiceDialog(AppWindow app, VoiceFeature voice) : base(app) {
        _voice = voice;
        _voice.Models.FindCards();
    }

    public override string Title => Texts.Of("voice.title");

    // Never on Delete: what was "Stop" a moment ago may just have finished.
    public override string FirstFocus =>
        _voice.Models.State is { IsReady: true, IsBusy: false } ? IdOf(_voice.Models.Card) : ModelId;

    public override void Back() => App.Open(new SettingsDialog(App, SettingsDialog.VoiceId));

    public override Control Build() {
        var state = _voice.Models.State;
        var (name, icon, press) = state.IsBusy
            ? (Texts.Of(state.IsPreparing ? "voice.stop" : "voice.stop_the_download"), Icons.Close,
                (Action) _voice.Models.Stop)
            : state.IsReady
                ? (Texts.Of("voice.delete_the_download"), Icons.Delete, () => Try(_voice.Remove))
                : (Texts.Of("voice.download", _voice.Models.MissingSize), Icons.Download, _voice.Models.Download);
        var about = !_voice.IsInstalled ? Texts.Of("voice.not_in_this_version")
            : state.IsPreparing ? Texts.Of(state.IsReady ? "voice.trying_the_graphics_card" : "voice.getting_ready")
            : state.Progress is { } percent ? Texts.Of("voice.downloading", percent)
            : state.HasFailed ? Texts.Of("voice.the_download_failed")
            : state.IsReady ? Texts.Of("voice.give_a_button")
            : Texts.Of("voice.stays_on_this_computer");
        var screen = Column(
            16,
            Column(3, Heading(Title, 28), Text(Texts.Of("voice.english_only"), 16, Theme.Quiet)),
            new Border { MinHeight = 72, Padding = new Thickness(16, 0), Child = Text(about, 18) },
            SettingRow(
                state.IsReady && !state.IsBusy ? DeleteId : ModelId, name,
                new IconView(icon, 20) { Margin = new Thickness(0, 0, 4, 0) }, press, name
            )
        );
        if (!state.IsReady || state.IsBusy) return screen;
        var places = Column(
            6, Text(Texts.Of("voice.runs_on"), 16, Theme.Quiet), Place(null, Texts.Of("voice.processor"))
        );
        foreach (var card in _voice.Models.Cards) places.Children.Add(Place(card.Id, card.Name));
        places.Children.Add(
            new Border {
                Padding = new Thickness(16, 0),
                Child = Text(
                    Texts.Of(
                        state.HasCardFailed ? "voice.the_graphics_card_cannot" : "voice.what_a_graphics_card_does"
                    ), 16, Theme.Quiet
                )
            }
        );
        screen.Children.Insert(2, places);
        return screen;
    }

    private static string IdOf(string? card) => card is null ? ProcessorId : CardPrefix + card;

    private ActionButton Place(string? card, string name) =>
        Choice(
            IdOf(card), name, card == _voice.Models.Card, () => Try(() => _voice.RunOn(card)),
            Texts.Of("voice.run_on", name)
        );

    private void Try(Action change) {
        try {
            change();
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            App.Toast(Texts.Of("voice.still_in_use"));
        }
    }
}
