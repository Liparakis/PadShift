using Avalonia.Controls;
using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Lab.Actions;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Dialogs;

/// <summary>Chooses what one button does: its usual job, another button's job for an extra button, or a custom action.</summary>
internal sealed class ActionDialog(AppWindow app, PadControl control) : Shell.Screen(app)
{
    private const string RolePrefix = "role:";
    private const string ActionPrefix = "action:";

    private bool IsExtra => PadControls.IsExtra(control);
    private ControlMap Map => App.Library.Current.Settings.Controls;

    public override string Title => ButtonNames.Of(control, App.Library.Shown);
    public override string FirstFocus => IsExtra ? Map.ActionOf(control) is { } id ? ActionPrefix + id : RolePrefix + Map.RoleOf(control) : "move";

    public override Control Build()
    {
        var tools = Row(10);
        if (!IsExtra) tools.Children.Add(Button("move", ButtonLook.Action, "Swap", Move, "Swap with another button"));
        tools.Children.Add(Button("new", ButtonLook.Action, "New action", () => App.Open(new NewActionDialog(App, id => Assign(App, control, m => m.WithAction(control, id))))));
        if (Map.RoleOf(control) == PadControl.Menu) tools.Children.Add(Button("menu", ButtonLook.Action, "Quick menu", () => App.Open(new QuickMenuDialog(App))));
        if (App.Actions.Find(Map.ActionOf(control)) is { } current) tools.Children.Add(Button("edit", ButtonLook.Action, "Edit", () => App.Open(new EditActionDialog(App, control, current.Id)), $"Edit {current.Name}"));

        var list = Column(2);
        var own = Map.RoleOf(control);
        var isFree = Map.ActionOf(control) is null;
        list.Children.Add(BuildRole(IsExtra ? control : own, isFree && (!IsExtra || own == control)));
        if (Map.ActionOf(control) is { } missing && App.Actions.IsMissing(missing)) list.Children.Add(BuildAction(missing, "Missing action", "Not on this computer"));
        foreach (var action in App.Actions.All) list.Children.Add(BuildAction(action.Id, action.Name, NewActionDialog.NameOf(action.Kind)));
        foreach (var action in BuiltInActions.All) list.Children.Add(BuildAction(action.Id, action.Name, ""));
        if (IsExtra)
        {
            foreach (var role in ControlMap.ExtraRoles) list.Children.Add(BuildRole(role, isFree && role == own));
        }

        return Column(16, Heading(Title, 28), tools, new ScrollViewer { MaxHeight = 380, Content = list });
    }

    /// <summary>Gives a button its new job and goes back to where it was chosen.</summary>
    public static void Assign(AppWindow app, PadControl control, Func<ControlMap, ControlMap> change)
    {
        app.Library.Change("Button", p => p with { Settings = p.Settings with { Controls = change(p.Settings.Controls) } });
        Leave(app, control);
    }

    public static void Leave(AppWindow app, PadControl control)
    {
        if (PadControls.IsExtra(control)) app.Open(new ExtrasDialog(app, control));
        else app.CloseDialog(ControllerWidget.IdOf(control));
    }

    private void Move()
    {
        App.CloseDialog(ControllerWidget.IdOf(control));
        App.PickUp(control);
    }

    private ActionButton BuildRole(PadControl role, bool isChosen)
    {
        var name = role == control && IsExtra ? "Nothing" : RoleTexts.Name(role);
        var button = !IsExtra ? "Usual" : role == control ? "" : ButtonNames.Of(Map.ControlFor(role), App.Library.Shown);
        return Choice(RolePrefix + role, Row(12, Text(name, 18), Text(button, 15, Theme.Quiet)), isChosen,
            () => Assign(App, control, m => IsExtra ? m.Assign(control, role) : m.WithAction(control, null)), button.Length > 0 ? $"{name}, {button}" : name);
    }

    private ActionButton BuildAction(string id, string name, string kind) =>
        Choice(ActionPrefix + id, Row(12, Text(name, 18), Text(kind, 15, Theme.Quiet)), Map.ActionOf(control) == id, () => Assign(App, control, m => m.WithAction(control, id)), kind.Length > 0 ? $"{name}, {kind}" : name);
}
