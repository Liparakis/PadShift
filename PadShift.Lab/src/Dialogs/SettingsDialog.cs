using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Lab.Shell;
using PadShift.Platform.Windows.Desktop;
using PadShift.Platform.Windows.Updates;

namespace PadShift.Lab.Dialogs;

/// <summary>
/// What is not needed every day, in one list. Left and right change the row in use at once, and the controller beside the
/// list shows what that does.
/// </summary>
internal sealed class SettingsDialog(AppWindow app) : Shell.Screen(app)
{
    private const string PauseId = "pause";
    private const string UpdatesId = "updates";
    private const string AccentId = "accent";
    private const double RowHeight = 39;
    private static readonly string[] OffOn = ["Off", "On"];

    /// <param name="Use">Puts the choice with this index in use.</param>
    private sealed record Setting(string Id, string Name, string[] Choices, int Used, Action<int> Use);

    private readonly PadPreview _preview = new();
    private readonly Dictionary<string, SegmentView> _segments = [];
    private readonly TextBlock _about = new() { FontSize = 18, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, MinHeight = 50 };
    private AccentBar? _accent;
    private string _focused = "look";

    private LabSettings Settings => App.Library.Current.Settings;
    private bool IsPaused => App.Session.View.State == SessionState.Stopped;

    private IReadOnlyList<Setting> All =>
    [
        new("look", "Look", [.. Theme.All.Select(t => t.Name)], Theme.IsDark ? 0 : 1, i => App.UseTheme(Theme.Of(Theme.All[i].Name, Theme.AccentHue, Theme.IsGlass))),
        new("glass", "Glass", OffOn, Theme.IsGlass ? 1 : 0, i => App.UseTheme(Theme.Of(Theme.Name, Theme.AccentHue, i == 1))),
        new("rumble", "Vibration", [.. Vibration.Levels.Select(l => l.Name)], Vibration.Nearest(Settings.RumbleStrength), Vibrate),
        new("games", "In full-screen games", ["Rest", "Stay on"], Settings.SilentInFullscreen > 0 ? 0 : 1, i => Change("Full-screen games", s => s with { SilentInFullscreen = 1 - i })),
        new("animations", "Animations", OffOn, App.PrefersStillness ? 0 : 1, i => Change("Animations", s => s with { HighlightAnimationMs = i * LabSettings.Default.HighlightAnimationMs })),
        new("learn", "Learn how I move", OffOn, App.Session.Habits.IsOn ? 1 : 0, Learn),
        new("startup", "Start with Windows", OffOn, StartupEntry.IsOn ? 1 : 0, Start),
        .. App.Updates is { } updates ? [new Setting(UpdatesId, "Updates", ["Off", "Release", "Beta"], (int)updates.Channel, Update)] : Array.Empty<Setting>(),
    ];

    public override string Title => "Settings";
    public override string FirstFocus => _focused;
    public override double Width => 1120;

    public override bool Handle(AppCommand command, string focus)
    {
        if (command is not (AppCommand.Left or AppCommand.Right)) return false;
        if (focus == AccentId)
        {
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

    public override void Focused(string id)
    {
        _focused = id;
        ShowPreview();
    }

    public override void Live(in PadState reading) => _preview.Live(reading);

    public override Control Build()
    {
        foreach (var kept in new Control[] { _preview, _about }) (kept.Parent as Panel)?.Children.Remove(kept);
        var list = Column(0, [BuildSetting(All[0]), BuildAccent(), .. All.Skip(1).Select(BuildSetting), BuildPause(), new Border { Height = 14 }]);
        if (App.Updates is { Ready: { } version } ready) list.Children.Add(BuildLink("restart", $"Restart into {version}", ready.Restart));
        list.Children.Add(BuildLink("arrange", "Rearrange the front page", () =>
        {
            App.CloseDialog();
            App.Arrange();
        }));
        list.Children.Add(BuildLink("tools", "Every value", App.OpenTools));

        var side = Column(26, _preview, _about);
        side.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(side, 1);
        ShowPreview();
        return Column(14, new Border { Padding = new Thickness(16, 0), Child = Heading(Title, 30) }, new Grid { ColumnDefinitions = new ColumnDefinitions("560,*"), ColumnSpacing = 44, Children = { list, side } });
    }

    private Border BuildSetting(Setting setting)
    {
        Control value = setting.Choices == OffOn ? Knob(setting.Id, setting.Used == 1) : BuildSegments(setting);
        return BuildRow(setting.Id, setting.Name, value, () => setting.Use((setting.Used + 1) % setting.Choices.Length), $"{setting.Name}: {setting.Choices[setting.Used]}");
    }

    private Border BuildAccent()
    {
        _accent ??= new AccentBar(Theme, UseAccent);
        (_accent.Parent as Panel)?.Children.Remove(_accent);
        _accent.Show(Theme, App.PrefersStillness);
        // Pressing jumps a sixth of the way around, for those who do not want to go step by step.
        return BuildRow(AccentId, "Color", _accent, () => UseAccent(Theme.AccentHue < 0 ? 0 : (Theme.AccentHue + 60) % AccentColor.Hues), Theme.AccentHue < 0 ? "Color: none" : $"Color: hue {Theme.AccentHue}");
    }

    private void UseAccent(int hue) => App.UseTheme(Theme.Of(Theme.Name, hue, Theme.IsGlass));

    private SegmentView BuildSegments(Setting setting)
    {
        if (!_segments.TryGetValue(setting.Id, out var view)) _segments[setting.Id] = view = new SegmentView(setting.Choices, setting.Used, setting.Use);
        (view.Parent as Panel)?.Children.Remove(view);
        view.Show(setting.Used, Theme, App.PrefersStillness);
        return view;
    }

    private Border BuildPause()
    {
        var name = IsPaused ? "Go on" : "Pause now";
        var ways = Row(8, new Border { Background = Theme.Line, CornerRadius = new CornerRadius(17), Height = 34, Padding = new Thickness(14, 1, 14, 0), Child = Text(name, 17) }, Text("or hold", 17, Theme.Quiet), Glyph(PadControl.View, 24), Text("+", 17, Theme.Quiet), Glyph(PadControl.Menu, 24));
        return BuildRow(PauseId, "Pause", ways, App.Session.ToggleStopped, name);
    }

    // The arrow says that this leads somewhere else.
    private Border BuildLink(string id, string name, Action open)
    {
        var arrow = new IconView("M9 5L16 12L9 19", 18) { Margin = new Thickness(0, 0, 4, 0) };
        return BuildRow(id, name, arrow, open, name);
    }

    // The space around a row keeps the outline off the next one.
    private Border BuildRow(string id, string name, Control value, Action press, string label)
    {
        value.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(value, 1);
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { Text(name, 18), value } };
        var button = new ActionButton(id, ButtonLook.Quiet, Theme, row, press, label)
        {
            IsFilled = true, Height = RowHeight, Padding = new Thickness(16, 0, 8, 0), CornerRadius = new CornerRadius(16),
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        return new Border { Padding = new Thickness(0, 3), Child = button };
    }

    private void Vibrate(int level)
    {
        Change("Vibration", s => s with { RumbleStrength = Vibration.Levels[level].Strength });
        App.Session.TryRumble();
        if (!App.PrefersStillness) _preview.Shake(Vibration.Levels[level].Strength);
    }

    private void Start(int isOn)
    {
        try
        {
            StartupEntry.IsOn = isOn == 1;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            App.Toast("Windows did not allow this");
        }

        App.Draw();
    }

    private void Update(int channel)
    {
        App.Updates!.Channel = (UpdateChannel)channel;
        App.Draw();
    }

    private void Learn(int isOn)
    {
        App.Session.Habits.IsOn = isOn == 1;
        App.SaveHabits();
        App.Draw();
    }

    private void Change(string what, Func<LabSettings, LabSettings> change) => App.Library.Change(what, p => p with { Settings = change(p.Settings) });

    // One line, and only where the name of the row leaves a question open.
    private void ShowPreview()
    {
        var rests = Settings.SilentInFullscreen > 0;
        _about.Text = _focused switch
        {
            "glass" => "Your wallpaper shines through",
            "games" => rests ? "The game gets the controller to itself" : "PadShift keeps clicking inside the game",
            "learn" => "What you click often gets easier to hit. It stays on this PC",
            "startup" => "It waits next to the clock, without opening this window",
            UpdatesId => App.Updates?.About,
            PauseId => IsPaused ? "Paused. The same two buttons bring it back" : "Works everywhere, even in games. Hold them for 5 seconds to get the original controls back",
            "tools" => "All numbers behind PadShift, for experts",
            _ => "",
        };
        var controls = App.Library.Current.Settings.Controls;
        _preview.Show(App.Library.Shown, Theme, isAwake: !(IsPaused || _focused == "games" && rests),
            _focused == PauseId ? [controls.ControlFor(PadControl.View), controls.ControlFor(PadControl.Menu)] : []);
    }
}
