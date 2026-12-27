using System.Security;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Shell;
using PadShift.Platform.Windows.Desktop;

namespace PadShift.Lab.Dialogs;

/// <summary>What can be chosen in Settings, and what it does. How it looks is up to the screen that shows it.</summary>
internal sealed class SettingsList(AppWindow app) {
    public const string PageId = "page";
    public const string LookId = "look";
    public const string PauseId = "pause";
    public const string UpdatesId = "updates";
    public const string LanguageId = "language";
    public const string VoiceId = "voice";
    public const string VibrationId = "rumble";
    public const string AccentId = "accent";
    public const string ButtonsId = "own_buttons";
    private readonly string[] _offOn = [Texts.Of("common.off"), Texts.Of("common.on")];

    /// <summary>The controller vibrated this strongly to show a choice.</summary>
    public event Action<double>? Shaken;

    public bool IsPaused => app.Session.View.State == SessionState.Stopped;
    private Theme Skin => app.Skin;
    private LabSettings Settings => app.Library.Current.Settings;
    private bool Rests => Settings.SilentInFullscreen > 0;

    public IReadOnlyList<Setting> All => [
        new(
            PageId, Texts.Of("settings.front_page"), [.. Layout.All.Select(l => l.Name())],
            Layout.All.ToList().IndexOf(app.Layout), UsePage
        ),
        new(
            LookId, Texts.Of("settings.look"),
            [.. Theme.All.Select(t => Texts.Of("theme." + t.Name.ToLowerInvariant()))], Skin.IsDark ? 0 : 1,
            i => app.UseTheme(Theme.Of(Theme.All[i].Name, Skin.AccentHue, Skin.IsGlass))
        ),
        new(
            "glass", Texts.Of("settings.glass"), _offOn, Skin.IsGlass ? 1 : 0,
            i => app.UseTheme(Theme.Of(Skin.Name, Skin.AccentHue, i == 1))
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
            "animations", Texts.Of("settings.animations"), _offOn, app.PrefersStillness ? 0 : 1,
            i => Change(
                Texts.Of("settings.animations"),
                s => s with { HighlightAnimationMs = i * LabSettings.Default.HighlightAnimationMs }
            )
        ),
        new("learn", Texts.Of("settings.learn_how_i_move"), _offOn, app.Session.Habits.IsOn ? 1 : 0, Learn),
        new("startup", Texts.Of("settings.start_with_windows"), _offOn, StartupEntry.IsOn ? 1 : 0, Start)
    ];

    /// <summary>One line, and only where the name of a setting leaves a question open.</summary>
    public string AboutOf(string id) {
        return id switch {
            VibrationId => Texts.Of("settings.press_to_choose_what_it"),
            "glass" => Texts.Of("settings.your_wallpaper_shines_through"),
            "games" => Rests
                ? Texts.Of("settings.the_game_gets_the_controller")
                : Texts.Of("settings.padshift_keeps_clicking_inside_the"),
            "learn" => Texts.Of("settings.what_you_click_often_gets"),
            "startup" => Texts.Of("settings.it_waits_next_to_the"),
            UpdatesId => app.Updates?.About ?? "",
            VoiceId => Texts.Of("voice.talk_instead_of_typing"),
            PauseId => IsPaused
                ? Texts.Of("settings.paused_the_same_two_buttons")
                : Texts.Of("settings.works_everywhere_even_in_games"),
            "tools" => Texts.Of("settings.all_numbers_behind_padshift_for"),
            _ => ""
        };
    }

    /// <summary>How the controller shows what a setting does: whether it is awake, and the buttons that light up.</summary>
    public (bool IsAwake, PadControl[] Lit) PreviewOf(string id) {
        var controls = Settings.Controls;
        return (!(IsPaused || (id == "games" && Rests)),
            id == PauseId ? [controls.ControlFor(PadControl.View), controls.ControlFor(PadControl.Menu)] : []);
    }

    public bool IsSwitch(Setting setting) {
        return setting.Choices == _offOn;
    }

    public void UseAccent(int hue) {
        app.UseTheme(Theme.Of(Skin.Name, hue, Skin.IsGlass));
    }

    // The other page shows its settings in its own way.
    private void UsePage(int index) {
        app.UseLayout(Layout.All[index]);
        Pages.OpenSettings(app, PageId);
    }

    private void Vibrate(int level) {
        Change(Texts.Of("settings.vibration"), s => s with { RumbleStrength = Vibration.Levels[level].Strength });
        app.Session.TryRumble();
        if (!app.PrefersStillness) Shaken?.Invoke(Vibration.Levels[level].Strength);
    }

    private void Start(int isOn) {
        try {
            StartupEntry.IsOn = isOn == 1;
        } catch (Exception e) when
            (e is IOException or UnauthorizedAccessException or SecurityException) {
            app.Toast(Texts.Of("settings.windows_did_not_allow_this"));
        }

        app.Draw();
    }

    private void Learn(int isOn) {
        app.Session.Habits.IsOn = isOn == 1;
        app.SaveHabits();
        app.Draw();
    }

    private void Change(string what, Func<LabSettings, LabSettings> change) {
        app.Library.Change(what, p => p with { Settings = change(p.Settings) });
    }
}

/// <param name="Use">Puts the choice with this index in use.</param>
internal sealed record Setting(string Id, string Name, string[] Choices, int Used, Action<int> Use);
