using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>
///     What is not needed every day, in one list. Left and right change the row in use at once, and the controller beside
///     the
///     list shows what that does.
/// </summary>
/// <param name="start">The row that is focused first.</param>
internal sealed class SettingsDialog(AppWindow app, string start = SettingsList.LookId) : Screen(app) {
    private readonly TextBlock _about = new()
        { FontSize = 18, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, MinHeight = 50 };

    private readonly SettingsList _list = new(app);
    private readonly PadPreview _preview = new();
    private readonly Dictionary<string, SegmentView> _segments = [];

    private AccentBar? _accent;
    private string _focused = start;

    public override string Title => Texts.Of("common.settings");
    public override string FirstFocus => _focused;
    public override double Width => 1120;

    public override bool Handle(AppCommand command, string focus) {
        if (command is not (AppCommand.Left or AppCommand.Right)) return false;
        if (focus == SettingsList.AccentId) {
            var hue = AccentBar.Next(Theme.AccentHue, command == AppCommand.Right ? 1 : -1);
            if (hue != Theme.AccentHue) _list.UseAccent(hue);
            return true;
        }

        // The list is all there is, so left and right never leave it.
        if (_list.All.FirstOrDefault(s => s.Id == focus) is not { } setting) return true;
        var next = setting.Used + (command == AppCommand.Right ? 1 : -1);
        if (next >= 0 && next < setting.Choices.Length) setting.Use(next);
        return true;
    }

    public override void Focused(string id) {
        _focused = id;
        ShowPreview();
    }

    public override void Live(in PadState reading) {
        _preview.Live(reading);
    }

    public override Control Build() {
        foreach (var kept in new Control[] { _preview, _about }) (kept.Parent as Panel)?.Children.Remove(kept);
        _list.Shaken -= _preview.Shake;
        _list.Shaken += _preview.Shake;
        var all = _list.All;
        var list = Column(
            0,
            [
                BuildSetting(all[0]), BuildSetting(all[1]), BuildAccent(), .. all.Skip(2).Select(BuildSetting), BuildPause(),
                new Border { Height = 14 }
            ]
        );
        if (App.Languages is { } languages) {
            list.Children.Add(
                BuildLink(
                    SettingsList.LanguageId, Texts.Of("language.title"), () => App.Open(new LanguageDialog(App, languages)),
                    Texts.Current.Name
                )
            );
        }

        if (App.Voice is { } voice)
            list.Children.Add(BuildLink(SettingsList.VoiceId, Texts.Of("voice.title"), () => App.Open(new VoiceDialog(App, voice))));
        if (App.Updates is { } updates) {
            list.Children.Add(
                BuildLink(
                    SettingsList.UpdatesId, Texts.Of("settings.updates"), () => App.Open(new UpdatesDialog(App, updates)),
                    updates.State.Ready is { } version
                        ? Texts.Of("settings.is_ready", version)
                        : UpdatesDialog.NameOf(updates.State.Channel)
                )
            );
        }

        list.Children.Add(
            BuildLink(
                SettingsList.ButtonsId, Texts.Of("own_button.your_buttons"), () => App.Open(new OwnButtonsDialog(App)),
                $"{App.Desk.Buttons.Count}"
            )
        );
        list.Children.Add(
            BuildLink(
                "arrange", Texts.Of("settings.rearrange_the_front_page"), () => {
                    App.CloseDialog();
                    App.Arrange();
                }
            )
        );
        list.Children.Add(BuildLink("tools", Texts.Of("settings.every_value"), App.OpenTools));

        // Ends in the middle of a row, which says that there is more.
        var rows = Scroll(list, 488);
        var side = Column(26, _preview, _about);
        side.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(side, 1);
        ShowPreview();
        return Column(
            14, new Border { Padding = new Thickness(16, 0), Child = Heading(Title, 30) },
            new Grid {
                ColumnDefinitions = new ColumnDefinitions("560,*"), ColumnSpacing = 44, Children = { rows, side }
            }
        );
    }

    private Border BuildSetting(Setting setting) {
        Control value = _list.IsSwitch(setting) ? Knob(setting.Id, setting.Used == 1) : BuildSegments(setting);
        // Its strength is chosen with left and right, so pressing is free for the rest.
        Action press = setting.Id == SettingsList.VibrationId
            ? () => App.Open(new VibrationDialog(App))
            : () => setting.Use((setting.Used + 1) % setting.Choices.Length);
        return SettingRow(setting.Id, setting.Name, value, press, $"{setting.Name}: {setting.Choices[setting.Used]}");
    }

    private Border BuildAccent() {
        _accent ??= new AccentBar(Theme, _list.UseAccent);
        (_accent.Parent as Panel)?.Children.Remove(_accent);
        _accent.Show(Theme, App.PrefersStillness);
        // Pressing jumps a sixth of the way around, for those who do not want to go step by step.
        return SettingRow(
            SettingsList.AccentId, Texts.Of("settings.color"), _accent,
            () => _list.UseAccent(Theme.AccentHue < 0 ? 0 : (Theme.AccentHue + 60) % AccentColor.Hues),
            Theme.AccentHue < 0 ? Texts.Of("settings.color_none") : Texts.Of("settings.color_hue", Theme.AccentHue)
        );
    }

    private SegmentView BuildSegments(Setting setting) {
        if (!_segments.TryGetValue(setting.Id, out var view))
            _segments[setting.Id] = view = new SegmentView(setting.Choices, setting.Used, setting.Use);
        (view.Parent as Panel)?.Children.Remove(view);
        view.Show(setting.Used, Theme, App.PrefersStillness);
        return view;
    }

    private Border BuildPause() {
        var name = _list.IsPaused ? Texts.Of("settings.go_on") : Texts.Of("settings.pause_now");
        var ways = Row(
            8,
            new Border {
                Background = Theme.Line, CornerRadius = new CornerRadius(17), Height = 34,
                Padding = new Thickness(14, 1, 14, 0), Child = Text(name, 17)
            }, Text(Texts.Of("settings.or_hold"), 17, Theme.Quiet), Glyph(PadControl.View, 24),
            Text("+", 17, Theme.Quiet), Glyph(PadControl.Menu, 24)
        );
        return SettingRow(SettingsList.PauseId, Texts.Of("settings.pause"), ways, App.Session.ToggleStopped, name);
    }

    // The arrow says that this leads somewhere else.
    private Border BuildLink(string id, string name, Action open, string value = "") {
        var arrow = new IconView("M9 5L16 12L9 19", 18) { Margin = new Thickness(0, 0, 4, 0) };
        return SettingRow(
            id, name, Row(10, Text(value, 17, Theme.Quiet), arrow), open, value.Length > 0 ? $"{name}: {value}" : name
        );
    }

    private void ShowPreview() {
        _about.Text = _list.AboutOf(_focused);
        var (isAwake, lit) = _list.PreviewOf(_focused);
        _preview.Show(App.Library.Shown, Theme, isAwake, lit);
    }
}
