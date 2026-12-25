using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media.Immutable;
using PadShift.Core.Input;
using PadShift.Core.Settings;
using PadShift.Lab.Calibration;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Everything that is not needed every day, on one screen. Each choice applies at once, so it can be seen or felt.</summary>
internal sealed class SettingsDialog(AppWindow app) : Shell.Screen(app)
{
    private const string LookPrefix = "look:";
    private const string RumblePrefix = "rumble:";
    private const double Gap = 14;
    private static readonly (string Name, double Strength)[] RumbleLevels = [("Off", 0), ("Light", 0.2), ("Medium", 0.35), ("Strong", 0.8)];

    private LabSettings Settings => App.Library.Current.Settings;
    private bool IsConnected => App.Monitor.Device is not null && App.Library.Shown == App.Library.Connected;

    public override string Title => "Settings";
    public override string FirstFocus => LookPrefix + Theme.Name;
    public override double Width => 1160;

    public override Control Build()
    {
        var cards = new Grid { ColumnDefinitions = new ColumnDefinitions("1.15*,*,*"), RowDefinitions = new RowDefinitions("Auto,Auto"), ColumnSpacing = Gap, RowSpacing = Gap };
        Put(BuildLook(), 0, 0, rows: 2);
        Put(Card("Vibration", BuildRumble()), 1, 0);
        Put(Card("In full-screen games", BuildGames()), 2, 0);
        Put(Card("Your hands", BuildHands()), 1, 1);
        Put(Card("Pause from anywhere", BuildPause()), 2, 1);
        return Column(Gap + 4, Heading(Title, 30), cards, BuildTiles());

        void Put(Control card, int column, int row, int rows = 1)
        {
            Grid.SetColumn(card, column);
            Grid.SetRow(card, row);
            Grid.SetRowSpan(card, rows);
            cards.Children.Add(card);
        }
    }

    private Border Card(string name, Control content) => new()
    {
        Background = new ImmutableSolidColorBrush(Theme.Mix(0.05)), CornerRadius = new CornerRadius(22), Padding = new Thickness(20, 16, 20, 20),
        Child = Column(14, Heading(name, 20), content),
    };

    // The real controller in both looks, so nobody has to imagine them.
    private Border BuildLook()
    {
        var looks = Column(12, [.. Theme.All.Select(BuildPreview)]);
        return Card("Look", Column(12, looks, Switch("animations", "Animations", !App.PrefersStillness, ToggleAnimations)));
    }

    private ActionButton BuildPreview(Theme theme)
    {
        var isUsed = theme == Theme;
        var name = Row(8, new TextBlock { Text = theme.Name, FontSize = 17, Foreground = theme.Ink });
        if (isUsed) name.Children.Add(new IconView(Icons.Tick, 17, weight: 2.6) { [Avalonia.Controls.Documents.TextElement.ForegroundProperty] = theme.Ink });
        name.VerticalAlignment = VerticalAlignment.Center;
        var picture = new Border
        {
            Background = theme.Paper, BorderBrush = Theme.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Height = 98, Padding = new Thickness(16, 0),
            Child = Row(18, new PadView(App.Library.Shown, theme, 128), name),
        };
        return new ActionButton(LookPrefix + theme.Name, ButtonLook.Spot, Theme, picture, () => App.UseTheme(theme), $"{theme.Name} look")
        {
            CornerRadius = new CornerRadius(14), IsChosen = isUsed, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
    }

    // The lab tools can set anything between, so the nearest one is shown.
    private Grid BuildRumble()
    {
        var used = RumbleLevels.MinBy(l => Math.Abs(l.Strength - Settings.RumbleStrength)).Name;
        return Segments([.. RumbleLevels.Select(level => (RumblePrefix + level.Name, level.Name, level.Name == used, (Action)(() =>
        {
            App.Library.Change("Vibration", p => p with { Settings = p.Settings with { RumbleStrength = level.Strength } });
            App.Session.TryRumble();
        })))]);
    }

    private Grid BuildGames()
    {
        var isSilent = Settings.SilentInFullscreen > 0;
        return Segments([("games:off", "PadShift rests", isSilent, () => Set(1)), ("games:on", "Stays on", !isSilent, () => Set(0))]);

        void Set(double silent) => App.Library.Change("Full-screen games", p => p with { Settings = p.Settings with { SilentInFullscreen = silent } });
    }

    private StackPanel BuildHands()
    {
        var habits = App.Session.Habits;
        var learn = Switch("learn", "Learn how I move", habits.IsOn, () =>
        {
            habits.IsOn = !habits.IsOn;
            App.SaveHabits();
            App.Draw();
        });
        Control test = IsConnected ? Row(0, Button("calibrate", ButtonLook.Action, "Take the one-minute test", () => App.Open(new CalibrationDialog(App)))) : Text("Wake up your controller to test it", 16, Theme.Quiet);
        return Column(12, test, learn);
    }

    private StackPanel BuildPause() => Column(12,
        Row(14, Glyph(PadControl.View, 40), Text("+", 22, Theme.Quiet), Glyph(PadControl.Menu, 40)), Text("Hold both for a second", 16, Theme.Quiet));

    private Grid BuildTiles()
    {
        var tiles = new List<ActionButton>
        {
            Tile("lessons", new IconView(Icons.Hybrid, 26, solid: Icons.HybridSolid), "Show me the controls", () => App.Open(new WelcomeDialog(App))),
            Tile("arrange", new IconView(Icons.Arrange, 26), "Move things around", () =>
            {
                App.CloseDialog();
                App.Arrange();
            }),
        };
        var extras = App.Library.Shown.Extras.Count;
        if (extras > 0 || IsConnected) tiles.Add(Tile("extras", new IconView(Icons.Add, 26), "Extra buttons", () => App.Open(extras == 0 ? new AddExtraDialog(App) : new ExtrasDialog(App))));
        tiles.Add(Tile("tools", new IconView(Icons.Tools, 26), "Every value", App.OpenTools));
        return Even(tiles, Gap);
    }

    private ActionButton Tile(string id, IconView icon, string name, Action press) => new(id, ButtonLook.Item, Theme, Row(14, icon, Text(name, 18)), press, name)
    {
        IsOpen = true, MinHeight = 72, Padding = new Thickness(18, 10), CornerRadius = new CornerRadius(18), HorizontalAlignment = HorizontalAlignment.Stretch,
    };

    /// <summary>Choices beside each other. The one in use is filled and has a bar, so it does not only differ by brightness.</summary>
    private Grid Segments(IReadOnlyList<(string Id, string Name, bool IsUsed, Action Choose)> choices) => Even([.. choices.Select(c =>
    {
        var name = Text(c.Name, 16);
        name.HorizontalAlignment = HorizontalAlignment.Center;
        var bar = new Border { Width = 18, Height = 3, CornerRadius = new CornerRadius(1.5), HorizontalAlignment = HorizontalAlignment.Center, Opacity = c.IsUsed ? 1 : 0 };
        bar[!Border.BackgroundProperty] = name[!Avalonia.Controls.Documents.TextElement.ForegroundProperty];
        return new ActionButton(c.Id, ButtonLook.Part, Theme, Column(4, name, bar), c.Choose, c.Name)
        {
            IsOpen = c.IsUsed, IsChosen = c.IsUsed, Height = 52, CornerRadius = new CornerRadius(14), HorizontalAlignment = HorizontalAlignment.Stretch,
        };
    })], 4);

    private static Grid Even(IReadOnlyList<ActionButton> buttons, double gap)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions(string.Join(",", buttons.Select(_ => "*"))), ColumnSpacing = gap };
        for (var i = 0; i < buttons.Count; i++) Grid.SetColumn(buttons[i], i);
        row.Children.AddRange(buttons);
        return row;
    }

    private void ToggleAnimations() => App.Library.Change("Animations", p => p with { Settings = p.Settings with { HighlightAnimationMs = App.PrefersStillness ? LabSettings.Default.HighlightAnimationMs : 0 } });
}
