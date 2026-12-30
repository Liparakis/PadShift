using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Lab.Shell;
using PadShift.Lab.Storage;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Dialogs;

/// <summary>
///     Every setting at once, as a name and what it is set to. Each one is changed where it stands: a switch flips, a
///     choice goes on to the next one, a slider is taken hold of, and an arrow leads to more. The controller beside
///     them
///     shows what was chosen.
/// </summary>
/// <remarks>
///     A slider is taken hold of before it moves, since left and right go between the columns. A pointer that passes
///     over
///     a setting does not choose it, or it could never reach what is below.
/// </remarks>
/// <param name="start">The setting that is focused first.</param>
internal sealed class SettingsPage(AppWindow app, string start) : Screen(app) {
    private const double ColumnWidth = 324, ColumnGap = 48, RowHeight = 32, GroupGap = 26;

    // Of a row below the name of its group.
    private const double Indent = 14;

    // At the right end of every row, so that all values end at the same place.
    private const double SignWidth = 13, SliderWidth = 190;

    private readonly StackPanel _about = new() { Orientation = Orientation.Horizontal, Spacing = 14 };
    private readonly SettingsList _list = new(app);
    private readonly PadPreview _preview = new() { ClipToBounds = false, IsHitTestVisible = false };
    private readonly Dictionary<string, ValueSlider> _sliders = [];
    private AccentBar? _accent;
    private Dictionary<string, Entry> _entries = [];
    private bool _isHeld;
    private string _shown = start;

    // The direction that is moving the focus right now, or null.
    private AppCommand? _way;

    public override string Title => Texts.Of("common.settings");
    public override string FirstFocus => _shown;
    public override bool IsPage => true;
    public override string Tab => Pages.Settings;

    private LabSettings Settings => App.Library.Current.Settings;

    public override bool Handle(AppCommand command, string focus) {
        _way = command <= AppCommand.Right ? command : null;
        // One that leads nowhere must not count for what the pointer goes to next.
        Dispatcher.UIThread.Post(() => _way = null);
        if (command == AppCommand.Reset && focus == _shown && _sliders.ContainsKey(focus)) {
            var parameter = ParameterCatalog.Find(focus)!;
            Set(parameter, parameter.Default);
            return true;
        }

        if (!_isHeld) return Pages.Handle(App, command, Pages.Settings);
        if (command is AppCommand.Left or AppCommand.Right)
            _entries[_shown].Step!(command == AppCommand.Right ? 1 : -1);
        else if (command is AppCommand.Back or AppCommand.Accept) Hold(false);
        return true;
    }

    public override void Focused(string id) {
        var way = _way;
        _way = null;
        if (!_entries.ContainsKey(id) || id == _shown) return;
        if (_isHeld) {
            // Only a pointer gets here. The slider stays, and the controller lets go of it.
            _isHeld = false;
            ShowAbout();
        }

        if (way is null) return;
        _shown = id;
        ShowAbout();
    }

    public override void Live(in PadState reading) {
        _preview.Live(reading);
    }

    public override Control Build() {
        (_about.Parent as Panel)?.Children.Remove(_about);
        _list.Shaken -= _preview.Shake;
        _list.Shaken += _preview.Shake;
        var page = Pages.Build(
            App, Pages.Settings,
            _isHeld
                ? [
                    new Hint(PadControl.DPad, Texts.Of("stage.adjust")),
                    new Hint(PadControl.A, Texts.Of("common.done"), () => Hold(false))
                ]
                : [
                    new Hint(PadControl.A, Texts.Of("stage.change"), () => Press(_entries[_shown])),
                    new Hint(PadControl.B, Texts.Of("stage.back"), Back)
                ]
        );
        var (look, feel, pointer, system) = (BuildLook(), BuildFeel(), BuildPointer(), BuildSystem());
        _entries = look.Concat(feel).Concat(pointer).Concat(system).ToDictionary(e => e.Id);
        if (!_entries.ContainsKey(_shown)) _shown = SettingsList.LookId;

        var (body, view) = (Pages.BodyOf(App), App.Room.View);
        var width = Math.Min(body.Width, ColumnWidth * (1 + (view.TextFactor - 1) * 0.8));
        var hasTwo = body.Width >= 2 * width + ColumnGap;
        StackPanel[] groups = [
            Group(Texts.Of("settings.appearance"), look), Group(Texts.Of("feel.pointer"), pointer),
            Group(Texts.Of("settings.feel"), feel), Group(Texts.Of("settings.system"), system)
        ];
        var gap = GroupGap * view.Spacing;
        Control list = hasTwo
            ? new StackPanel {
                Orientation = Orientation.Horizontal, Spacing = ColumnGap,
                Children = { Column(gap, groups[..2]), Column(gap, groups[2..]) }
            }
            : Column(gap, groups);
        foreach (var group in groups) group.Width = width;
        Pages.PlacePad(App, page, _preview, body.X + (hasTwo ? 2 * width + ColumnGap : width) + 40);
        Pages.Place(page, Scroll(list, body.Height), body.X, body.Y);
        _about.MaxWidth = body.Width - 220 * view.TextFactor;
        Pages.PlaceNote(App, page, _about, body.X);
        ShowAbout();
        return page;
    }

    private Entry[] BuildLook() {
        var hue = Theme.AccentHue;
        var accent = new Entry(SettingsList.AccentId, Texts.Of("settings.color"), "", BuildAccent) {
            Step = way => _list.UseAccent(AccentBar.Next(hue, way)),
            Label = hue < 0 ? Texts.Of("settings.color_none") : Texts.Of("settings.color_hue", hue)
        };
        return [
            Link(
                SettingsList.PageId, Texts.Of("settings.front_page"), App.Layout.Name(), () =>
                    App.Open(new PageMenu(App))
            ),
            Choice(SettingsList.LookId), accent, Choice("animations"), Choice("sounds"),
            Link(
                SettingsList.ButtonsId, Texts.Of("own_button.your_buttons"), $"{App.Desk.Buttons.Count}",
                () => App.Open(new OwnButtonsDialog(App))
            ),
            Link(
                SettingsList.SizeId, Texts.Of("size.title"), ViewDialog.NameOf(App.Room.View), () =>
                    App.Open(new ViewDialog(App))
            ),
            Link(
                "arrange", Texts.Of("settings.rearrange_the_front_page"), "", () => App.Arrange()
            )
        ];
    }

    private Entry[] BuildFeel() {
        return [
            Choice(SettingsList.VibrationId),
            Link(
                SettingsList.VibrateForId, Texts.Of("settings.when_to_vibrate"), "", () =>
                    App.Open(new VibrationDialog(App)), Texts.Of("vibration.warnings_and_pausing_padshift_always")
            ),
            Choice("learn"), .. AbilityTexts.All.Select(BuildAbility)
        ];
    }

    private Entry[] BuildPointer() {
        return [
            .. FeelWidget.Values.Select(BuildValue),
            Link(
                "tune", Texts.Of("settings.calibrate"), "", () => App.Open(new TuneDialog(App)),
                Texts.Of("movement.calibrate_it_or_let_it")
            )
        ];
    }

    private List<Entry> BuildSystem() {
        List<Entry> all = [
            Choice("games"), Choice("startup"),
            new(
                SettingsList.PauseId, Texts.Of("settings.pause"),
                Texts.Of(_list.IsPaused ? "settings.go_on" : "settings.pause_now"), null,
                App.Session.ToggleStopped
            ) { About = _list.AboutOf(SettingsList.PauseId) }
        ];
        if (App.Rest is { } rest)
            all.Insert(
                1, Link(
                    "rest", Texts.Of("rest.title"), "", () => App.Open(new RestDialog(App, rest)),
                    Texts.Of("rest.about")
                )
            );
        if (App.Languages is { } languages)
            all.Add(
                Link(
                    SettingsList.LanguageId, Texts.Of("language.title"), Texts.Current.Name,
                    () => App.Open(new LanguageDialog(App, languages))
                )
            );
        if (App.Voice is { } voice)
            all.Add(
                Link(
                    SettingsList.VoiceId, Texts.Of("voice.title"), "", () => App.Open(new VoiceDialog(App, voice))
                )
            );
        if (App.Updates is { } updates)
            all.Add(
                Link(
                    SettingsList.UpdatesId, Texts.Of("settings.updates"),
                    updates.State.Ready is { } version
                        ? Texts.Of("settings.is_ready", version)
                        : UpdatesDialog.NameOf(updates.State.Channel),
                    () => App.Open(new UpdatesDialog(App, updates))
                )
            );
        all.Add(Link("help", Texts.Of("help.title"), "", () => App.Open(new HelpDialog(App)), Texts.Of("help.about")));
        all.Add(
            Link(SettingsList.CreditsId, Texts.Of("credits.title"), "", () => App.Open(new CreditsDialog(App)))
        );
        all.Add(Link("tools", Texts.Of("settings.every_value"), "", App.OpenTools));
        return all;
    }

    private Entry Link(string id, string name, string value, Action open, string? about = null) {
        return new Entry(id, name, value, null, open) { About = about ?? _list.AboutOf(id), Sign = Icons.Onward };
    }

    private Entry Choice(string id) {
        var setting = _list.All.Single(s => s.Id == id);
        if (setting.IsSwitch) {
            return new Entry(
                id, setting.Name, setting.Choices[setting.Used], () => Small(id, setting.Used == 1),
                () => setting.Use(1 - setting.Used)
            ) { About = _list.AboutOf(id) };
        }

        return new Entry(
            id, setting.Name,
            setting.Used == Setting.Another ? Texts.Of("settings.from_the_page") : setting.Choices[setting.Used], null,
            () => setting.Use((setting.Used + 1) % setting.Choices.Length)
        ) { About = _list.AboutOf(id), Sign = Icons.Turn };
    }

    private Entry BuildAbility(Abilities ability) {
        var (name, isOn) = (AbilityTexts.NameOf(ability), App.Library.Current.Abilities.HasFlag(ability));
        return new Entry(
            "ability:" + ability, name, Texts.Of(isOn ? "common.on" : "common.off"),
            () => Small("ability:" + ability, isOn),
            () => App.Library.Change(name, p => p with { Abilities = p.Abilities ^ ability })
        ) { About = AbilityTexts.Describe(ability) };
    }

    private Entry BuildValue((string Id, string Label, bool IsPercent) value) {
        var parameter = ParameterCatalog.Find(value.Id)!;
        var current = parameter.Get(Settings);
        if (!_sliders.TryGetValue(value.Id, out var slider)) {
            _sliders[value.Id] = slider = new ValueSlider(parameter, current, value.IsPercent)
                { Height = 28 };
            slider.Moved += next => Set(parameter, next);
        }

        slider.Width = SliderWidth * App.Room.View.TextFactor;
        slider.Set(current, _isHeld && _shown == value.Id, App.PrefersStillness);
        return new Entry(value.Id, value.Label, slider.Reading, () => slider) {
            Step = way => Set(parameter, Math.Round(parameter.Get(Settings) + way * parameter.Step, 6))
        };
    }

    private void Set(Parameter parameter, double value) {
        if (parameter.Get(Settings) == value) return;
        App.Library.Change(
            FeelWidget.Values.First(v => v.Id == parameter.Id).Label,
            p => p with { Settings = parameter.Apply(p.Settings, value) }
        );
    }

    private AccentBar BuildAccent() {
        _accent ??= new AccentBar(Theme, _list.UseAccent) { Width = SliderWidth };
        _accent.Show(Theme, App.PrefersStillness);
        return _accent;
    }

    private StackPanel BuildPauseWays() {
        return Row(
            8, Text(Texts.Of("common.hold"), 15, Theme.Quiet), Glyph(PadControl.View), Text("+", 15, Theme.Quiet),
            Glyph(PadControl.Menu)
        );
    }

    // A switch as high as the text beside it.
    private Viewbox Small(string id, bool isOn) {
        return new Viewbox {
            Height = 21 * App.Room.View.TextFactor, Child = new Panel { Children = { Knob(id, isOn) } }
        };
    }

    private StackPanel Group(string name, IReadOnlyCollection<Entry> entries) {
        var heading = Heading(name, 20);
        heading.Margin = new Thickness(0, 0, 0, 6);
        return Column(0, [heading, .. entries.Select(BuildRow)]);
    }

    private ActionButton BuildRow(Entry entry) {
        var value = entry.Control?.Invoke();
        if (value?.Parent is Panel last) last.Children.Remove(value);
        if (value is null) {
            value = Row(9, Text(entry.Value, 16, Theme.Quiet));
            if (entry.Sign is { } sign)
                ((Panel) value).Children.Add(new IconView(sign, SignWidth, 2.4) { Opacity = 0.5 });
        }

        TextElement.SetForeground(value, Theme.Ink);
        value.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(value, 1);
        var name = Text(entry.Name, 16);
        (name.TextWrapping, name.TextTrimming) = (TextWrapping.NoWrap, TextTrimming.CharacterEllipsis);
        name.Margin = new Thickness(Indent, 0, 0, 0);
        var row = new ActionButton(
            entry.Id, ButtonLook.Quiet, Theme, new Grid {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { name, value }
            }, () => Press(entry), entry.Label ?? $"{entry.Name}: {entry.Value}".TrimEnd(' ', ':')
        ) {
            LightsUp = true, Height = App.Room.View.Row(RowHeight), Padding = default,
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
        // It is shown below the list, where a screen reader does not look for it.
        AutomationProperties.SetHelpText(row, entry.About ?? "");
        return row;
    }

    private void Press(Entry entry) {
        _shown = entry.Id;
        if (entry.Press is { } press) press();
        else Hold(true);
        // What it did may not have changed anything that is built again.
        if (_entries.ContainsKey(_shown)) ShowAbout();
    }

    private void Hold(bool isHeld) {
        _isHeld = isHeld;
        App.Draw(_shown);
    }

    private void ShowAbout() {
        var entry = _entries[_shown];
        _about.Children.Clear();
        if (entry.Id == SettingsList.PauseId) _about.Children.Add(BuildPauseWays());
        if (entry.About is { Length: > 0 } about) {
            var text = Text(about, 15, Theme.Quiet);
            text.MaxWidth = Math.Max(120, _about.MaxWidth - (_about.Children.Count > 0 ? 180 : 0));
            _about.Children.Add(text);
        }

        var (isAwake, lit) = _list.PreviewOf(_shown);
        _preview.Show(App.Library.Shown, Theme, isAwake, lit);
    }

    /// <summary>One line of the page.</summary>
    /// <param name="Control">Makes what shows and changes it at the end of its row. Null shows its value in
    /// words.</param>
    /// <param name="Press">What pressing it does. Null takes hold of it.</param>
    private sealed record Entry(
        string Id, string Name, string Value, Func<Control>? Control, Action? Press = null
    ) {
        public string? About { get; init; }

        /// <summary>The icon after the value, which says what pressing it does.</summary>
        public string? Sign { get; init; }

        /// <summary>What a screen reader says, when that is not the name and the value.</summary>
        public string? Label { get; init; }

        /// <summary>Moves it by one step while it is held.</summary>
        public Action<int>? Step { get; init; }
    }
}
