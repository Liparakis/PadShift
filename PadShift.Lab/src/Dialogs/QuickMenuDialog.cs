using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using PadShift.Core.Input;
using PadShift.Core.Settings;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Shows the quick menu of the current profile as it looks while it is open. Each place can get another action.</summary>
internal sealed class QuickMenuDialog(AppWindow app, int focused = 0) : Shell.Screen(app)
{
    private const double RadiusX = 218, RadiusY = 168, PillWidth = 186, PillHeight = 44, Tall = 400;

    private QuickMenuLayout Menu => App.Library.Current.Settings.Menu;

    public override string Title => "Quick menu";
    public override string FirstFocus => IdOf(focused);
    public override double Width => 680;

    /// <summary>Which way a place lies, for people who cannot see the drawing.</summary>
    public static string WayOf(int place) =>
        new[] { "Up", "Up right", "Right", "Down right", "Down", "Down left", "Left", "Up left" }[place];

    /// <summary>Puts an action in a place, or empties it, and goes back to the menu.</summary>
    public static void Put(AppWindow app, int place, string? action)
    {
        app.Library.Change("Quick menu", p => p with { Settings = p.Settings with { Menu = p.Settings.Menu.With(place, action) } });
        app.Open(new QuickMenuDialog(app, place));
    }

    public override Control Build()
    {
        const double width = 2 * RadiusX + PillWidth;
        var wheel = new Canvas { Width = width, Height = Tall };
        var ring = new Ellipse { Width = RadiusX * 1.1, Height = RadiusY * 1.1, Stroke = Theme.Line, StrokeThickness = 1 };
        Canvas.SetLeft(ring, (width - ring.Width) / 2);
        Canvas.SetTop(ring, (Tall - ring.Height) / 2);
        wheel.Children.Add(ring);
        for (var place = 0; place < QuickMenuLayout.Places; place++)
        {
            var (at, angle) = (place, place * 2 * Math.PI / QuickMenuLayout.Places);
            var name = Menu.Actions[place] is { } action ? App.Actions.NameOf(action) : "Empty";
            var pill = Button(IdOf(place), ButtonLook.Action, Menu.Actions[place] is { } id ? Row(9, new IconView(ActionIcons.PathOf(id), 19), Text(name, 15.5)) : Text(name, 16, Theme.Quiet), () => App.Open(new MenuPlaceDialog(App, at)), $"{WayOf(place)}: {name}");
            (pill.Width, pill.Height, pill.Padding) = (PillWidth, PillHeight, new Thickness(4));
            Canvas.SetLeft(pill, width / 2 + Math.Sin(angle) * RadiusX - PillWidth / 2);
            Canvas.SetTop(pill, Tall / 2 - Math.Cos(angle) * RadiusY - PillHeight / 2);
            wheel.Children.Add(pill);
        }

        var how = Row(8, Text("Hold", 16, Theme.Quiet), Glyph(PadControl.Menu));
        how.Measure(Size.Infinity);
        Canvas.SetLeft(how, (width - how.DesiredSize.Width) / 2);
        Canvas.SetTop(how, (Tall - how.DesiredSize.Height) / 2);
        wheel.Children.Add(how);

        var page = Column(16, Heading(Title, 28), wheel);
        if (!Menu.Equals(QuickMenuLayout.Default)) page.Children.Add(Row(0, Button("reset", ButtonLook.Action, "Reset", Reset, "Bring back the usual quick menu")));
        return page;
    }

    private static string IdOf(int place) => "place:" + place;

    private void Reset()
    {
        App.Library.Change("Quick menu", p => p with { Settings = p.Settings with { Menu = QuickMenuLayout.Default } });
        App.Open(new QuickMenuDialog(App));
    }
}
