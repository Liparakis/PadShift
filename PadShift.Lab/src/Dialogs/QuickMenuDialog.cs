using Avalonia.Controls;
using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Core.Settings;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Shows the quick menu of the current profile exactly as it looks while it is open. Each place can get another action.</summary>
internal sealed class QuickMenuDialog(AppWindow app, int focused = 0) : Shell.Screen(app)
{
    private QuickMenuLayout Menu => App.Library.Current.Settings.Menu;

    public override string Title => "Quick menu";
    public override string FirstFocus => IdOf(focused);
    public override double Width => 680;

    /// <summary>Which way a place lies, for people who cannot see the drawing.</summary>
    public static string WayOf(int place) =>
        new[] { "Up", "Up right", "Right", "Down right", "Down", "Down left", "Left", "Up left" }[place];

    private static void Put(AppWindow app, int place, string? action)
    {
        app.Library.Change("Quick menu", p => p with { Settings = p.Settings with { Menu = p.Settings.Menu.With(place, action) } });
        app.Open(new QuickMenuDialog(app, place));
    }

    /// <summary>Opens the choice of an action for one slice.</summary>
    public static void Pick(AppWindow app, int place)
    {
        var current = app.Library.Current.Settings.Menu.Actions[place];
        app.Open(new ActionPickerDialog(app, new ActionSlot(
            $"Quick menu, {WayOf(place).ToLowerInvariant()}", () => new WheelMark(place), current, ActionDialog.Nothing, null, action => Put(app, place, action), () => app.Open(new QuickMenuDialog(app, place)))
        {
            // It is already open when a choice is made, so it cannot open itself.
            Now = current is null ? ActionDialog.Nothing : app.Actions.NameOf(current), Hidden = BuiltInActions.QuickMenu,
        }));
    }

    public override Control Build()
    {
        var wheel = new WheelView(Menu, App.Actions.NameOf, App.Library.Shown.Symbols, App.Library.Current.Settings.Controls, (place, outline) =>
        {
            var name = Menu.Actions[place] is { } action ? App.Actions.NameOf(action) : "Empty";
            return new ActionButton(IdOf(place), ButtonLook.Spot, Theme, "", () => Pick(App, place), $"{WayOf(place)}: {name}") { Outline = outline };
        });
        var page = Column(12, Column(4, Heading(Title, 26), Row(8, Text("Hold", 16, Theme.Quiet), Glyph(PadControl.Menu), Text("to open it. Choose a slice to change it", 16, Theme.Quiet))), wheel);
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
