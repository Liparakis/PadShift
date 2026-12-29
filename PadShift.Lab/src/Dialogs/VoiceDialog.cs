using Avalonia;
using Avalonia.Controls;
using PadShift.Lab.Shell;
using PadShift.Lab.Speech;
using PadShift.Platform.Windows.Speech;

namespace PadShift.Lab.Dialogs;

/// <summary>The download that voice needs, and how to use it afterwards.</summary>
internal sealed class VoiceDialog : Shell.Screen {
    private const string ModelId = "model", ProcessorId = "processor", CardPrefix = "card:", DeleteId = "delete";
    private const string DefaultMicrophoneId = "microphone", MicrophonePrefix = "microphone:";
    private readonly VoiceFeature _voice;
    private bool _hasPickedPlace;

    public VoiceDialog(AppWindow app, VoiceFeature voice) : base(app) {
        _voice = voice;
        _voice.Models.FindCards();
        Task.Run(_voice.Microphones.Find);
    }

    public override string Title => Texts.Of("voice.title");

    // Never on Delete: what was "Stop" a moment ago may just have finished.
    public override string FirstFocus =>
        _voice.Models.State is not { IsReady: true, IsBusy: false } ? ModelId
        : _hasPickedPlace ? IdOf(_voice.Models.Card)
        : IdOf(_voice.Microphones.Chosen);

    public override void Back() => Pages.OpenSettings(App, SettingsList.VoiceId);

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
        var canChoose = state is { IsReady: true, IsBusy: false };
        var model = SettingRow(
            canChoose ? DeleteId : ModelId, name, new IconView(icon, 20) { Margin = new Thickness(0, 0, 4, 0) }, press,
            name
        );
        var count = _voice.Phrases.All.Count;
        var commands = SettingRow(
            "commands", Texts.Of("voice_command.your_voice_commands"),
            Text(count > 0 ? $"{count}" : Texts.Of("voice_command.none_yet"), 16, Theme.Quiet),
            () => App.Open(new VoiceCommandsDialog(App, _voice)), Texts.Of("voice_command.your_voice_commands")
        );
        return Column(
            16, Column(3, Heading(Title, 34), Text(Texts.Of("voice.english_only"), 16, Theme.Quiet)),
            new Border { MinHeight = 72, Child = Text(about, 18) },
            commands,
            canChoose ? Scroll(Column(16, BuildMicrophones(), BuildPlaces(state), model), 340) : model
        );
    }

    private StackPanel BuildMicrophones() {
        var (chosen, connected) = (_voice.Microphones.Chosen, _voice.Microphones.Connected);
        var list = Column(
            6, Text(Texts.Of("voice.microphone"), 16, Theme.Quiet),
            Microphone(null, Texts.Of("voice.the_one_windows_uses"))
        );
        foreach (var microphone in connected) list.Children.Add(Microphone(microphone, microphone.Name));
        if (chosen is not null && connected.All(m => m.Id != chosen.Id))
            list.Children.Add(Microphone(chosen, Texts.Of("voice.not_connected", chosen.Name)));
        list.Children.Add(
            new Border {
                Child = Text(Texts.Of("voice.about_controllers"), 16, Theme.Quiet)
            }
        );
        return list;
    }

    private StackPanel BuildPlaces(ModelState state) {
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
        return places;
    }

    private static string IdOf(VoiceMicrophone? microphone) =>
        microphone is null ? DefaultMicrophoneId : MicrophonePrefix + microphone.Id;

    private ActionButton Microphone(VoiceMicrophone? microphone, string name) =>
        Choice(
            IdOf(microphone), name, microphone?.Id == _voice.Microphones.Chosen?.Id,
            () => Try(() => _voice.Microphones.Use(microphone)), Texts.Of("voice.listen_with", name)
        );

    private static string IdOf(string? card) => card is null ? ProcessorId : CardPrefix + card;

    private ActionButton Place(string? card, string name) =>
        Choice(
            IdOf(card), name, card == _voice.Models.Card, () => {
                _hasPickedPlace = true;
                Try(() => _voice.RunOn(card));
            }, Texts.Of("voice.run_on", name)
        );

    private void Try(Action change) {
        try {
            change();
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            App.Toast(Texts.Of("voice.still_in_use"));
        }
    }
}
