using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Dialogs;

/// <summary>
///     Every setting at once, as a name and what it is set to. Pressing one changes it. Color and the values of the
///     pointer have a slider below, and the controller beside them shows what was chosen.
/// </summary>
/// <remarks>
///     A slider is taken hold of before it moves, since left and right go between the columns. A pointer that passes over
///     a setting does not choose it, or it could never reach what is below.
/// </remarks>
/// <param name="start">The setting that is focused first.</param>
internal sealed class SettingsPage(AppWindow app, string start) : Screen(app) {
    private const double Left = Pages.Left, ColumnWidth = 290, ColumnGap = 44, Top = 88;
    private const double RowHeight = 26, DetailTop = 548, DetailScale = 1.35;

    private readonly StackPanel _detail = new() { Spacing = 14 };
    private readonly SettingsList _list = new(app);
    private readonly PadPreview _preview = new() { Width = Pages.PadWidth, ClipToBounds = false, IsHitTestVisible = false };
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
            ShowDetail();
        }

        if (way is null) return;
        _shown = id;
        ShowDetail();
    }

    public override void Live(in PadState reading) {
        _preview.Live(reading);
    }

    public override Control Build() {
        foreach (var kept in new Control[] { _preview, _detail }) (kept.Parent as Panel)?.Children.Remove(kept);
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
        page.Children.Insert(0, _preview);
        Canvas.SetLeft(_preview, Pages.PadLeft);
        Canvas.SetTop(_preview, Pages.PadTop);

        var (look, feel, pointer, system) = (BuildLook(), BuildFeel(), BuildPointer(), BuildSystem());
        _entries = look.Concat(feel).Concat(pointer).Concat(system).ToDictionary(e => e.Id);
        if (!_entries.ContainsKey(_shown)) _shown = SettingsList.LookId;
        Pages.Place(
            page,
            Column(18, Group(Texts.Of("settings.look"), look), Group(Texts.Of("feel.pointer"), pointer)), Left, Top
        );
        Pages.Place(
            page,
            Column(18, Group(Texts.Of("settings.feel"), feel), Group(Texts.Of("settings.system"), system)),
            Left + ColumnWidth + ColumnGap, Top
        );
        Pages.Place(page, _detail, Left, DetailTop);
        ShowDetail();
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
                SettingsList.PageId, Texts.Of("settings.front_page"), App.Layout.Name(), () => App.Open(new PageMenu(App))
            ),
            Link(
                SettingsList.LookId, Texts.Of("settings.look"), Theme.Definition.Name, () => App.Open(new SkinMenu(App))
            ),
            accent, Choice("glass"), Choice("animations"),
            Link(
                SettingsList.ButtonsId, Texts.Of("own_button.your_buttons"), $"{App.Desk.Buttons.Count}",
                () => App.Open(new OwnButtonsDialog(App))
            ),
            new Entry(
                "arrange", Texts.Of("settings.rearrange_the_front_page"), "", null, () => {
                    App.CloseDialog();
                    App.Arrange();
                }
            )
        ];
    }

    private Entry[] BuildFeel() {
        return [
            Choice(SettingsList.VibrationId),
            new Entry(
                SettingsList.VibrateForId, Texts.Of("vibration.vibrate_for"), "", null, () => App.Open(new VibrationDialog(App))
            ) { About = Texts.Of("vibration.warnings_and_pausing_padshift_always") },
            Choice("learn"), .. AbilityTexts.All.Select(BuildAbility)
        ];
    }

    private Entry[] BuildPointer() {
        return [
            .. FeelWidget.Values.Select(BuildValue),
            new Entry("tune", Texts.Of("movement.make_it_yours"), "", null, () => App.Open(new TuneDialog(App)))
                { About = Texts.Of("movement.calibrate_it_or_let_it") }
        ];
    }

    private List<Entry> BuildSystem() {
        List<Entry> all = [
            Choice("games"), Choice("startup"),
            new(
                SettingsList.PauseId, Texts.Of("settings.pause"),
                Texts.Of(_list.IsPaused ? "settings.go_on" : "settings.pause_now"), BuildPauseWays,
                App.Session.ToggleStopped
            ) { About = _list.AboutOf(SettingsList.PauseId) }
        ];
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
        all.Add(Link("tools", Texts.Of("settings.every_value"), "", App.OpenTools));
        return all;
    }

    private Entry Link(string id, string name, string value, Action open) {
        return new Entry(id, name, value, null, open) { About = _list.AboutOf(id) };
    }

    private Entry Choice(string id) {
        var setting = _list.All.Single(s => s.Id == id);
        return new Entry(
            id, setting.Name, setting.Choices[setting.Used], null,
            () => setting.Use((setting.Used + 1) % setting.Choices.Length)
        ) { About = _list.AboutOf(id) };
    }

    private Entry BuildAbility(Abilities ability) {
        var (name, isOn) = (AbilityTexts.NameOf(ability), App.Library.Current.Abilities.HasFlag(ability));
        return new Entry(
            "ability:" + ability, name, Texts.Of(isOn ? "common.on" : "common.off"), null,
            () => App.Library.Change(name, p => p with { Abilities = p.Abilities ^ ability })
        ) { About = AbilityTexts.Describe(ability) };
    }

    private Entry BuildValue((string Id, string Label, bool IsPercent) value) {
        var parameter = ParameterCatalog.Find(value.Id)!;
        var current = parameter.Get(Settings);
        if (!_sliders.TryGetValue(value.Id, out var slider)) {
            _sliders[value.Id] = slider = new ValueSlider(parameter, current, value.IsPercent)
                { Width = 440, Height = 32 };
            slider.Moved += next => Set(parameter, next);
        }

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
        _accent ??= new AccentBar(Theme, _list.UseAccent) { Width = 440 };
        _accent.Show(Theme, App.PrefersStillness);
        return _accent;
    }

    private StackPanel BuildPauseWays() {
        return Row(
            8, Text(Texts.Of("common.hold"), 15, Theme.Quiet), Glyph(PadControl.View), Text("+", 15, Theme.Quiet),
            Glyph(PadControl.Menu)
        );
    }

    private StackPanel Group(string name, IReadOnlyCollection<Entry> entries) {
        var heading = Heading(name, 18);
        heading.Margin = new Thickness(0, 0, 0, 6);
        return Column(0, [heading, .. entries.Select(BuildRow)]);
    }

    private ActionButton BuildRow(Entry entry) {
        Control value = entry.Id == SettingsList.AccentId
            ? new Ellipse { Width = 13, Height = 13, Fill = Theme.Accent, VerticalAlignment = VerticalAlignment.Center }
            : Text(entry.Value, 15, Theme.Quiet);
        // These open a list.
        if (entry.Id is SettingsList.PageId or SettingsList.LookId) value = Row(7, value, new IconView(Icons.Open, 11, 2.4));
        TextElement.SetForeground(value, Theme.Ink);
        Grid.SetColumn(value, 1);
        return new ActionButton(
            entry.Id, ButtonLook.Quiet, Theme, new Grid {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { Text(entry.Name, 15), value }
            }, () => Press(entry), entry.Label ?? $"{entry.Name}: {entry.Value}".TrimEnd(' ', ':')
        ) {
            LightsUp = true, Width = ColumnWidth, Height = RowHeight, Padding = default,
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
    }

    private void Press(Entry entry) {
        _shown = entry.Id;
        if (entry.Press is { } press) press();
        else Hold(true);
        // What it did may not have changed anything that is built again.
        if (_entries.ContainsKey(_shown)) ShowDetail();
    }

    private void Hold(bool isHeld) {
        _isHeld = isHeld;
        App.Draw(_shown);
    }

    private void ShowDetail() {
        var entry = _entries[_shown];
        _detail.Children.Clear();
        // Everything else changes in its row, so there is nothing to show large.
        if (entry.Step is not null) {
            var name = Heading(entry.Name, 32);
            name.Foreground = Theme.Ink;
            _detail.Children.Add(name);
        }

        var row = Row(18);
        if (entry.Control?.Invoke() is { } control) {
            (control.Parent as Decorator)?.Child = null;
            row.Children.Add(
                new LayoutTransformControl {
                    LayoutTransform = new ScaleTransform(DetailScale, DetailScale), Child = control
                }
            );
        }

        if (entry.About is { Length: > 0 } about) {
            var text = Text(about, 15, Theme.Quiet);
            text.MaxWidth = row.Children.Count > 0 ? 330 : 600;
            row.Children.Add(text);
        }

        _detail.Children.Add(row);
        var (isAwake, lit) = _list.PreviewOf(_shown);
        _preview.Show(App.Library.Shown, Theme, isAwake, lit);
    }

    /// <summary>One line of the page.</summary>
    /// <param name="Control">Makes what changes it, if it can be changed here.</param>
    /// <param name="Press">What pressing it does. Null takes hold of it.</param>
    private sealed record Entry(
        string Id, string Name, string Value, Func<Control>? Control, Action? Press = null
    ) {
        public string? About { get; init; }

        /// <summary>What a screen reader says, when that is not the name and the value.</summary>
        public string? Label { get; init; }

        /// <summary>Moves it by one step while it is held.</summary>
        public Action<int>? Step { get; init; }
    }
}
