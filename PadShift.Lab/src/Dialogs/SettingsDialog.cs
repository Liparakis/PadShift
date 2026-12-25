using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Lab.Calibration;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>
/// What is not needed every day, in one list. Left and right change the row in use at once, and the controller beside the
/// list shows what that does.
/// </summary>
/// <remarks>Bright is what is in use, dim is what is not, and inverted is where the user is. Nothing else has a color.</remarks>
internal sealed class SettingsDialog(AppWindow app) : Shell.Screen(app)
{
    private const string PauseId = "pause";
    private const double RowHeight = 46;
    private const double NameWidth = 208;
    private const double Dim = 0.55;

    /// <param name="Use">Puts the choice with this index in use.</param>
    private sealed record Setting(string Id, string Name, string[] Choices, int Used, Action<int> Use);

    private readonly PadPreview _preview = new();
    private readonly TextBlock _about = new() { FontSize = 18, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, MinHeight = 50 };
    private string _focused = "look";

    private LabSettings Settings => App.Library.Current.Settings;
    private bool IsConnected => App.Monitor.Device is not null && App.Library.Shown == App.Library.Connected;
    private bool IsPaused => App.Session.View.State == SessionState.Stopped;

    private IReadOnlyList<Setting> All =>
    [
        new("look", "Look", [.. Theme.All.Select(t => t.Name)], Theme.All.ToList().IndexOf(Theme), i => App.UseTheme(Theme.All[i])),
        new("rumble", "Vibration", [.. Vibration.Levels.Select(l => l.Name)], Vibration.Nearest(Settings.RumbleStrength), Vibrate),
        new("games", "In full-screen games", ["Rest", "Stay on"], Settings.SilentInFullscreen > 0 ? 0 : 1, i => Change("Full-screen games", s => s with { SilentInFullscreen = 1 - i })),
        new("animations", "Animations", ["Off", "On"], App.PrefersStillness ? 0 : 1, i => Change("Animations", s => s with { HighlightAnimationMs = i * LabSettings.Default.HighlightAnimationMs })),
        new("learn", "Learn how I move", ["Off", "On"], App.Session.Habits.IsOn ? 1 : 0, Learn),
    ];

    public override string Title => "Settings";
    public override string FirstFocus => _focused;
    public override double Width => 1120;

    public override bool Handle(AppCommand command, string focus)
    {
        if (command is not (AppCommand.Left or AppCommand.Right)) return false;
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
        var list = Column(0, [.. All.Select(BuildSetting), BuildPause(), new Border { Height = 1, Background = Theme.Line, Margin = new Thickness(16, 12) }]);
        if (IsConnected) list.Children.Add(BuildLink("calibrate", "Fit PadShift to my hands", () => App.Open(new CalibrationDialog(App))));
        list.Children.Add(BuildLink("lessons", "Show me the controls", () => App.Open(new WelcomeDialog(App))));
        list.Children.Add(BuildLink("arrange", "Rearrange the front page", () =>
        {
            App.CloseDialog();
            App.Arrange();
        }));
        var extras = App.Library.Shown.Extras.Count;
        if (extras > 0 || IsConnected) list.Children.Add(BuildLink("extras", extras > 0 ? "Extra buttons" : "Add extra buttons", () => App.Open(extras == 0 ? new AddExtraDialog(App) : new ExtrasDialog(App))));
        list.Children.Add(BuildLink("tools", "Every value", App.OpenTools));

        var side = Column(26, _preview, _about);
        side.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(side, 1);
        ShowPreview();
        return Column(18, new Border { Padding = new Thickness(16, 0), Child = Heading(Title, 30) }, new Grid { ColumnDefinitions = new ColumnDefinitions("560,*"), ColumnSpacing = 44, Children = { list, side } });
    }

    private ActionButton BuildSetting(Setting setting)
    {
        var choices = Row(0, [.. setting.Choices.Select((name, i) => BuildChoice(name, i == setting.Used, () => setting.Use(i)))]);
        return BuildRow(setting.Id, setting.Name, choices, () => setting.Use((setting.Used + 1) % setting.Choices.Length), $"{setting.Name}: {setting.Choices[setting.Used]}");
    }

    // The bar shows the choice in use by shape too, not only by brightness.
    private static Border BuildChoice(string name, bool isUsed, Action use)
    {
        var text = Text(name, 18, isUsed ? 1 : Dim);
        if (isUsed) text.TextDecorations = [new TextDecoration { Location = TextDecorationLocation.Underline, StrokeThickness = 2, StrokeThicknessUnit = TextDecorationUnit.Pixel, StrokeOffset = 5, StrokeOffsetUnit = TextDecorationUnit.Pixel }];
        var choice = new Border { Background = Brushes.Transparent, Padding = new Thickness(0, 8, 24, 8), Child = text };
        choice.PointerPressed += (_, e) =>
        {
            e.Handled = true;
            use();
        };
        return choice;
    }

    private ActionButton BuildPause()
    {
        var gesture = Row(8, Text("Hold", 18, Dim), Glyph(PadControl.View, 24), Text("+", 18, Dim), Glyph(PadControl.Menu, 24));
        return BuildRow(PauseId, IsPaused ? "Go on" : "Pause", gesture, App.Session.ToggleStopped, IsPaused ? "Go on" : "Pause PadShift");
    }

    // The arrow says that this leads somewhere else.
    private ActionButton BuildLink(string id, string name, Action open)
    {
        var arrow = new IconView("M9 5L16 12L9 19", 18) { HorizontalAlignment = HorizontalAlignment.Right };
        var row = BuildRow(id, name, arrow, open, name);
        ((Grid)row.Content!).ColumnDefinitions = new ColumnDefinitions("*,Auto");
        return row;
    }

    private ActionButton BuildRow(string id, string name, Control value, Action press, string label)
    {
        value.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(value, 1);
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions($"{NameWidth},*"), Children = { Text(name, 18), value } };
        return new ActionButton(id, ButtonLook.Item, Theme, row, press, label) { Height = RowHeight, Padding = new Thickness(16, 0), HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    private void Vibrate(int level)
    {
        Change("Vibration", s => s with { RumbleStrength = Vibration.Levels[level].Strength });
        App.Session.TryRumble();
        if (!App.PrefersStillness) _preview.Shake(Vibration.Levels[level].Strength);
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
            "games" => rests ? "The game gets the controller to itself" : "PadShift keeps clicking inside the game",
            "learn" => "What you click often gets easier to hit. It stays on this PC",
            PauseId => IsPaused ? "Paused. The same two buttons bring it back" : "These two buttons work everywhere, even in games",
            "calibrate" => "A one-minute test sets speed and precision",
            "extras" => "For paddles and anything else on your controller",
            "tools" => "All numbers behind PadShift, for experts",
            _ => "",
        };
        var controls = App.Library.Current.Settings.Controls;
        _preview.Show(App.Library.Shown, Theme, isAwake: !(IsPaused || _focused == "games" && rests),
            _focused == PauseId ? [controls.ControlFor(PadControl.View), controls.ControlFor(PadControl.Menu)] : []);
    }
}
