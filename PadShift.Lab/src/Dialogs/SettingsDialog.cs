using System.Security;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Shell;
using PadShift.Platform.Windows.Desktop;

namespace PadShift.Lab.Dialogs;

/// <summary>
///     What is not needed every day, in one list. Left and right change the row in use at once, and the controller beside
///     the
///     list shows what that does.
/// </summary>
/// <param name="start">The row that is focused first.</param>
internal sealed class SettingsDialog(AppWindow app, string start = "look") : Screen(app) {
    private const string PauseId = "pause";
    public const string UpdatesId = "updates";
    public const string LanguageId = "language";
    public const string VoiceId = "voice";
    public const string VibrationId = "rumble";
    private const string AccentId = "accent";

    private readonly TextBlock _about = new()
        { FontSize = 18, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, MinHeight = 50 };

    private readonly string[] _offOn = [Texts.Of("common.off"), Texts.Of("common.on")];

    private readonly PadPreview _preview = new();
    private readonly Dictionary<string, SegmentView> _segments = [];

    private AccentBar? _accent;
    private string _focused = start;

    private LabSettings Settings => App.Library.Current.Settings;
    private bool IsPaused => App.Session.View.State == SessionState.Stopped;

    private IReadOnlyList<Setting> All => [
        new(
            "page", Texts.Of("settings.front_page"), [.. Layout.All.Select(l => l.Name())],
            Layout.All.ToList().IndexOf(App.Layout), i => App.UseLayout(Layout.All[i])
        ),
        new(
            "look", Texts.Of("settings.look"),
            [.. Theme.All.Select(t => Texts.Of("theme." + t.Name.ToLowerInvariant()))], Theme.IsDark ? 0 : 1,
            i => App.UseTheme(Theme.Of(Theme.All[i].Name, Theme.AccentHue, Theme.IsGlass))
        ),
        new(
            "glass", Texts.Of("settings.glass"), _offOn, Theme.IsGlass ? 1 : 0,
            i => App.UseTheme(Theme.Of(Theme.Name, Theme.AccentHue, i == 1))
        ),
        new(
            VibrationId, Texts.Of("settings.vibration"), [.. Vibration.Levels.Select(l => l.Name)],
            Vibration.Nearest(Settings.RumbleStrength), Vibrate
        ),
        new(
            "games", Texts.Of("settings.in_full_screen_games"),
            [Texts.Of("settings.rest"), Texts.Of("settings.stay_on")], Settings.SilentInFullscreen > 0 ? 0 : 1,
            i => Change(Texts.Of("settings.full_screen_games"), s => s with { SilentInFullscreen = 1 - i })
        ),
        new(
            "animations", Texts.Of("settings.animations"), _offOn, App.PrefersStillness ? 0 : 1,
            i => Change(
                Texts.Of("settings.animations"),
                s => s with { HighlightAnimationMs = i * LabSettings.Default.HighlightAnimationMs }
            )
        ),
        new("learn", Texts.Of("settings.learn_how_i_move"), _offOn, App.Session.Habits.IsOn ? 1 : 0, Learn),
        new("startup", Texts.Of("settings.start_with_windows"), _offOn, StartupEntry.IsOn ? 1 : 0, Start)
    ];

    public override string Title => Texts.Of("common.settings");
    public override string FirstFocus => _focused;
    public override double Width => 1120;

    public override bool Handle(AppCommand command, string focus) {
        if (command is not (AppCommand.Left or AppCommand.Right)) return false;
        if (focus == AccentId) {
            var hue = AccentBar.Next(Theme.AccentHue, command == AppCommand.Right ? 1 : -1);
            if (hue != Theme.AccentHue) UseAccent(hue);
            return true;
        }

        // The list is all there is, so left and right never leave it.
        if (All.FirstOrDefault(s => s.Id == focus) is not { } setting) return true;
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
        var list = Column(
            0,
            [
                BuildSetting(All[0]), BuildSetting(All[1]), BuildAccent(), .. All.Skip(2).Select(BuildSetting), BuildPause(),
                new Border { Height = 14 }
            ]
        );
        if (App.Languages is { } languages) {
            list.Children.Add(
                BuildLink(
                    LanguageId, Texts.Of("language.title"), () => App.Open(new LanguageDialog(App, languages)),
                    Texts.Current.Name
                )
            );
        }

        if (App.Voice is { } voice)
            list.Children.Add(BuildLink(VoiceId, Texts.Of("voice.title"), () => App.Open(new VoiceDialog(App, voice))));
        if (App.Updates is { } updates) {
            list.Children.Add(
                BuildLink(
                    UpdatesId, Texts.Of("settings.updates"), () => App.Open(new UpdatesDialog(App, updates)),
                    updates.State.Ready is { } version
                        ? Texts.Of("settings.is_ready", version)
                        : UpdatesDialog.NameOf(updates.State.Channel)
                )
            );
        }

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
        Control value = setting.Choices == _offOn ? Knob(setting.Id, setting.Used == 1) : BuildSegments(setting);
        // Its strength is chosen with left and right, so pressing is free for the rest.
        Action press = setting.Id == VibrationId
            ? () => App.Open(new VibrationDialog(App))
            : () => setting.Use((setting.Used + 1) % setting.Choices.Length);
        return SettingRow(setting.Id, setting.Name, value, press, $"{setting.Name}: {setting.Choices[setting.Used]}");
    }

    private Border BuildAccent() {
        _accent ??= new AccentBar(Theme, UseAccent);
        (_accent.Parent as Panel)?.Children.Remove(_accent);
        _accent.Show(Theme, App.PrefersStillness);
        // Pressing jumps a sixth of the way around, for those who do not want to go step by step.
        return SettingRow(
            AccentId, Texts.Of("settings.color"), _accent,
            () => UseAccent(Theme.AccentHue < 0 ? 0 : (Theme.AccentHue + 60) % AccentColor.Hues),
            Theme.AccentHue < 0 ? Texts.Of("settings.color_none") : Texts.Of("settings.color_hue", Theme.AccentHue)
        );
    }

    private void UseAccent(int hue) {
        App.UseTheme(Theme.Of(Theme.Name, hue, Theme.IsGlass));
    }

    private SegmentView BuildSegments(Setting setting) {
        if (!_segments.TryGetValue(setting.Id, out var view))
            _segments[setting.Id] = view = new SegmentView(setting.Choices, setting.Used, setting.Use);
        (view.Parent as Panel)?.Children.Remove(view);
        view.Show(setting.Used, Theme, App.PrefersStillness);
        return view;
    }

    private Border BuildPause() {
        var name = IsPaused ? Texts.Of("settings.go_on") : Texts.Of("settings.pause_now");
        var ways = Row(
            8,
            new Border {
                Background = Theme.Line, CornerRadius = new CornerRadius(17), Height = 34,
                Padding = new Thickness(14, 1, 14, 0), Child = Text(name, 17)
            }, Text(Texts.Of("settings.or_hold"), 17, Theme.Quiet), Glyph(PadControl.View, 24),
            Text("+", 17, Theme.Quiet), Glyph(PadControl.Menu, 24)
        );
        return SettingRow(PauseId, Texts.Of("settings.pause"), ways, App.Session.ToggleStopped, name);
    }

    // The arrow says that this leads somewhere else.
    private Border BuildLink(string id, string name, Action open, string value = "") {
        var arrow = new IconView("M9 5L16 12L9 19", 18) { Margin = new Thickness(0, 0, 4, 0) };
        return SettingRow(
            id, name, Row(10, Text(value, 17, Theme.Quiet), arrow), open, value.Length > 0 ? $"{name}: {value}" : name
        );
    }

    private void Vibrate(int level) {
        Change(Texts.Of("settings.vibration"), s => s with { RumbleStrength = Vibration.Levels[level].Strength });
        App.Session.TryRumble();
        if (!App.PrefersStillness) _preview.Shake(Vibration.Levels[level].Strength);
    }

    private void Start(int isOn) {
        try {
            StartupEntry.IsOn = isOn == 1;
        } catch (Exception e) when
            (e is IOException or UnauthorizedAccessException or SecurityException) {
            App.Toast(Texts.Of("settings.windows_did_not_allow_this"));
        }

        App.Draw();
    }

    private void Learn(int isOn) {
        App.Session.Habits.IsOn = isOn == 1;
        App.SaveHabits();
        App.Draw();
    }

    private void Change(string what, Func<LabSettings, LabSettings> change) {
        App.Library.Change(what, p => p with { Settings = change(p.Settings) });
    }

    // One line, and only where the name of the row leaves a question open.
    private void ShowPreview() {
        var rests = Settings.SilentInFullscreen > 0;
        _about.Text = _focused switch {
            VibrationId => Texts.Of("settings.press_to_choose_what_it"),
            "glass" => Texts.Of("settings.your_wallpaper_shines_through"),
            "games" => rests
                ? Texts.Of("settings.the_game_gets_the_controller")
                : Texts.Of("settings.padshift_keeps_clicking_inside_the"),
            "learn" => Texts.Of("settings.what_you_click_often_gets"),
            "startup" => Texts.Of("settings.it_waits_next_to_the"),
            UpdatesId => App.Updates?.About,
            VoiceId => Texts.Of("voice.talk_instead_of_typing"),
            PauseId => IsPaused
                ? Texts.Of("settings.paused_the_same_two_buttons")
                : Texts.Of("settings.works_everywhere_even_in_games"),
            "tools" => Texts.Of("settings.all_numbers_behind_padshift_for"),
            _ => ""
        };
        var controls = App.Library.Current.Settings.Controls;
        _preview.Show(
            App.Library.Shown, Theme, !(IsPaused || (_focused == "games" && rests)),
            _focused == PauseId ? [controls.ControlFor(PadControl.View), controls.ControlFor(PadControl.Menu)] : []
        );
    }

    /// <param name="Use">Puts the choice with this index in use.</param>
    private sealed record Setting(string Id, string Name, string[] Choices, int Used, Action<int> Use);
}
