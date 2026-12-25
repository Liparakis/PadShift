using Avalonia.Controls;
using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Core.Settings;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Shows the quick menu of the current profile exactly as it looks while it is open, with the actions for its slices.</summary>
internal sealed class QuickMenuDialog(AppWindow app, int place = 0) : BindingBoard(app, QuickMenuDialog.Prefix + place)
{
    private const string Prefix = "place:";

    private QuickMenuLayout Menu => App.Library.Current.Settings.Menu;

    public override string Title => "Quick menu";

    /// <summary>Which way a place lies, for people who cannot see the drawing.</summary>
    public static string WayOf(int place) =>
        new[] { "Up", "Up right", "Right", "Down right", "Down", "Down left", "Left", "Up left" }[place];

    protected override bool IsTarget(string id) => id.StartsWith(Prefix, StringComparison.Ordinal);

    protected override void Leave() => App.CloseDialog();

    protected override ActionSlot SlotOf(string target)
    {
        var at = PlaceOf(target);
        var current = Menu.Actions[at];
        return new ActionSlot($"Quick menu, {WayOf(at).ToLowerInvariant()}", () => new WheelMark(at), current, Put, () => App.Open(new QuickMenuDialog(App, at)))
        {
            // It is already open when a choice is made, so it cannot open itself.
            Now = current is null ? Nothing : App.Actions.NameOf(current), Reset = current is null ? null : "Clear", Hidden = BuiltInActions.QuickMenu,
        };

        void Put(string? action)
        {
            App.Library.Change("Quick menu", p => p with { Settings = p.Settings with { Menu = p.Settings.Menu.With(at, action) } });
            App.Open(new QuickMenuDialog(App, at));
        }
    }

    protected override Control BuildTargets()
    {
        var wheel = new WheelView(Menu, App.Actions.NameOf, App.Library.Shown.Symbols, App.Library.Current.Settings.Controls, PlaceOf(Target), (at, outline) =>
        {
            var name = Menu.Actions[at] is { } action ? App.Actions.NameOf(action) : "Empty";
            return new ActionButton(Prefix + at, ButtonLook.Spot, Theme, "", () => Choose(Prefix + at), $"{WayOf(at)}: {name}") { Outline = outline };
        });
        var side = Column(16, Column(4, Heading(Title, 28), Row(8, Text("Hold", 16, Theme.Quiet), Glyph(PadControl.Menu), Text("to open it", 16, Theme.Quiet))), wheel);
        var tools = Row(8, Button("done", ButtonLook.Action, "Done", Leave));
        if (!Menu.Equals(QuickMenuLayout.Default)) tools.Children.Add(Button("reset", ButtonLook.Action, "Reset the wheel", Reset, "Bring back the usual quick menu"));
        side.Children.Add(tools);
        return side;
    }

    private static int PlaceOf(string id) => id[^1] - '0';

    private void Reset()
    {
        App.Library.Change("Quick menu", p => p with { Settings = p.Settings with { Menu = QuickMenuLayout.Default } });
        App.Open(new QuickMenuDialog(App));
    }
}
