using Avalonia.Controls;
using PadShift.Core.Actions;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Chooses the action for one place of the quick menu.</summary>
internal sealed class MenuPlaceDialog(AppWindow app, int place) : Shell.Screen(app)
{
    private const string Nothing = "nothing";

    private string? Current => App.Library.Current.Settings.Menu.Actions[place];

    public override string Title => QuickMenuDialog.WayOf(place);
    public override string FirstFocus => Current ?? Nothing;

    public override Control Build()
    {
        var list = Column(2, Choice(Nothing, "Empty", Current is null, () => QuickMenuDialog.Put(App, place, null), "Empty"));
        if (Current is { } missing && App.Actions.IsMissing(missing)) list.Children.Add(Row(missing, "Not on this computer"));
        foreach (var action in App.Actions.All) list.Children.Add(Row(action.Id, NewActionDialog.NameOf(action.Kind)));

        // It is already open when a choice is made, so it cannot open itself.
        foreach (var action in BuiltInActions.All.Where(a => a.Id != BuiltInActions.QuickMenu)) list.Children.Add(Row(action.Id, ""));
        return Column(16, Heading(Title, 28),
            Row(10, Button("new", ButtonLook.Action, "New action", () => App.Open(new NewActionDialog(App, id => QuickMenuDialog.Put(App, place, id))))),
            new ScrollViewer { MaxHeight = 380, Content = list });
    }

    private ActionButton Row(string id, string kind)
    {
        var name = App.Actions.NameOf(id);
        return Choice(id, Row(12, Text(name, 18), Text(kind, 15, Theme.Quiet)), Current == id, () => QuickMenuDialog.Put(App, place, id), kind.Length > 0 ? $"{name}, {kind}" : name);
    }
}
