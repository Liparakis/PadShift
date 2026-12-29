using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using PadShift.Core.Actions;
using PadShift.Core.Session;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;
using PadShift.Lab.Speech;

namespace PadShift.Lab.Dialogs;

/// <summary>What the user says on the left, and every action for it on the right.</summary>
/// <param name="at">The place of the command to start with.</param>
internal sealed class VoiceCommandsDialog(AppWindow app, VoiceFeature voice, int at = 0)
    : BindingBoard(app, Prefix + at) {
    private const string Prefix = "phrase:";
    private const double Side = 440;

    public override string Title => Texts.Of("voice_command.your_voice_commands");
    public override string Tab => Pages.Settings;

    private IReadOnlyList<OwnPhrase> All => voice.Phrases.All;

    // Without one nothing ever listens for a command.
    private bool HasButton {
        get {
            var settings = App.Session.Settings;
            return settings.Controls.Actions.Select(a => a.Action)
                           .Concat(settings.Controls.Gestures.Select(g => g.Action))
                           .Concat(settings.Controls.Combos.Select(c => c.Action))
                           .Concat(settings.Menu.Actions).Concat(settings.SecondMenu.Actions)
                           .Contains(BuiltInActions.VoiceCommand);
        }
    }

    protected override bool IsTarget(string id) {
        return id.StartsWith(Prefix, StringComparison.Ordinal);
    }

    // Nothing is left of the commands.
    public override bool Handle(AppCommand command, string focus) {
        return command == AppCommand.Left && IsTarget(focus) || base.Handle(command, focus);
    }

    protected override void Leave() {
        App.Open(new VoiceDialog(App, voice));
    }

    protected override ActionSlot SlotOf(string target) {
        var place = PlaceOf(target);
        var phrase = place < All.Count ? All[place] : null;
        return new ActionSlot(
            phrase is null ? Texts.Of("voice_command.new") : Quoted(phrase),
            () => new IconView(ActionIcons.PathOf(BuiltInActions.VoiceCommand), 40), phrase?.Action, Put,
            () => Show(place)
        ) {
            Now = phrase is null ? Nothing : App.Actions.NameOf(phrase.Action),
            CanClear = phrase is not null,
            Hidden = BuiltInActions.VoiceCommand
        };

        void Put(string? action) {
            if (phrase is null) {
                // First what it does, then what to say for it.
                if (action is not null) AskWords(null, action);
                return;
            }

            if (action is null) voice.Phrases.Remove(phrase);
            else voice.Phrases.Put(phrase, phrase with { Action = action });
            Show(Math.Min(place, All.Count));
        }
    }

    protected override Control BuildTargets() {
        var cards = Column(4);
        for (var i = 0; i <= All.Count; i++) cards.Children.Add(Card(i));
        var side = Column(
            14, Heading(Title, 34), Text(
                Texts.Of(HasButton ? "voice_command.press_the_button_then_say" : "voice_command.no_button_yet"), 16,
                HasButton ? Theme.Quiet : 1
            ),
            // The one that Scroll makes belongs to the actions.
            new ScrollViewer { MaxHeight = 380, Content = cards }
        );
        if (PlaceOf(Target) < All.Count) {
            var phrase = All[PlaceOf(Target)];
            if (VoiceControl.NeedsConfirming(phrase.Action, App.Actions.Find(phrase.Action)))
                side.Children.Add(Text(Texts.Of("voice_command.asks_first"), 14, Theme.Quiet));
            side.Children.Add(
                Word("words", null, Texts.Of("voice_command.change_the_words"), () => AskWords(phrase, phrase.Action))
            );
        }

        side.Width = TargetsWidth;
        return side;
    }

    private ActionButton Card(int place) {
        var id = Prefix + place;
        var phrase = place < All.Count ? All[place] : null;
        var name = phrase is null ? Texts.Of("voice_command.new") : Quoted(phrase);
        var does = phrase is null ? "" : App.Actions.NameOf(phrase.Action);
        var face = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        face.Children.Add(
            phrase is null ? Row(12, new IconView(Icons.Add, 18), Text(name, 17, Theme.Quiet)) : Text(name, 17)
        );
        if (phrase is not null) {
            var action = Row(9, new IconView(ActionIcons.PathOf(phrase.Action), 18), Text(does, 15, Theme.Quiet));
            Grid.SetColumn(action, 1);
            face.Children.Add(action);
        }

        return new ActionButton(
            id, ButtonLook.Quiet, Theme, face, () => Choose(id), does.Length > 0 ? $"{name}: {does}" : name
        ) {
            LightsUp = true, IsChosen = id == Target, Height = 38, Padding = new Thickness(8, 0),
            CornerRadius = Theme.Round(8), HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
    }

    private void AskWords(OwnPhrase? old, string action) {
        var place = old is null ? All.Count : PlaceOf(Target);
        App.Open(
            new NameDialog(
                App, Texts.Of("voice_command.what_do_you_say"),
                old?.Phrase ?? App.Actions.NameOf(action)[..Math.Min(
                    App.Actions.NameOf(action).Length, OwnPhrases.LongestPhrase
                )],
                words => voice.Phrases.ProblemOf(words, old), words => {
                    if (!voice.Phrases.Put(old, new OwnPhrase(words, action))) return "save";
                    Show(place);
                    return null;
                }, () => Show(place), Texts.Of("voice_command.to_run", App.Actions.NameOf(action)),
                OwnPhrases.LongestPhrase
            )
        );
    }

    private void Show(int place) {
        App.Open(new VoiceCommandsDialog(App, voice, place));
    }

    private static string Quoted(OwnPhrase phrase) {
        return $"“{phrase.Phrase}”";
    }

    private static int PlaceOf(string target) {
        return int.Parse(target.AsSpan(Prefix.Length), CultureInfo.InvariantCulture);
    }
}
