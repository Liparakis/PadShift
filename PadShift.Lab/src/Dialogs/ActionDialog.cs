using Avalonia.Controls;
using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Lab.Actions;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Dialogs;

/// <summary>Chooses what one button does: its usual job, another button's job for an extra button, or a custom action.</summary>
/// <param name="gesture">The way of pressing it that gets an action, or null for a plain press.</param>
internal sealed class ActionDialog(AppWindow app, PadControl control, PadGesture? gesture = null) : Shell.Screen(app)
{
    private const string RolePrefix = "role:";
    private const string ActionPrefix = "action:";
    private const string TabPrefix = "tab:";

    private bool IsExtra => PadControls.IsExtra(control);
    private ControlMap Map => App.Library.Current.Settings.Controls;

    private string? UsualHold => RoleTexts.Hold(control, App.Library.Current, App.Library.Shown);
    private string? Current => gesture is { } g ? Map.ActionOf(g) : Map.ActionOf(control);

    public override string Title => gesture is { With: not null } pair ? ButtonNames.Of(pair, App.Library.Shown) : ButtonNames.Of(control, App.Library.Shown);
    public override string FirstFocus => gesture is { } g ? TabPrefix + g.Kind : IsExtra ? Map.ActionOf(control) is { } id ? ActionPrefix + id : RolePrefix + Map.RoleOf(control) : "move";

    public override Control Build()
    {
        var tools = Row(10);
        if (!IsExtra && gesture is null) tools.Children.Add(Button("move", ButtonLook.Action, "Swap", Move, "Swap with another button"));
        tools.Children.Add(Button("new", ButtonLook.Action, "New action", () => App.Open(new NewActionDialog(App, id => Assign(App, control, m => Put(m, id))))));
        if (Map.RoleOf(control) == PadControl.Menu && gesture is null) tools.Children.Add(Button("menu", ButtonLook.Action, "Quick menu", () => App.Open(new QuickMenuDialog(App))));
        if (App.Actions.Find(Current) is { } current) tools.Children.Add(Button("edit", ButtonLook.Action, "Edit", () => App.Open(new EditActionDialog(App, control, current.Id, m => Put(m, null))), $"Edit {current.Name}"));

        var list = Column(2);
        var own = Map.JobOf(control);
        var isFree = Current is null;
        if (gesture is not null)
        {
            var usual = gesture.Value.Kind == GestureKind.Hold ? UsualHold : null;
            var content = usual is null ? Text("No action", 18) : (Control)Row(12, Text(usual, 18), Text("Usual", 15, Theme.Quiet));
            list.Children.Add(Choice(RolePrefix + "none", content, isFree, () => Assign(App, control, m => Put(m, null)), usual ?? "No action"));
        }
        else list.Children.Add(BuildRole(IsExtra ? control : own, isFree && (!IsExtra || own == control)));
        if (Current is { } missing && App.Actions.IsMissing(missing)) list.Children.Add(BuildAction(missing, "Missing action", "Not on this computer"));
        foreach (var action in App.Actions.All) list.Children.Add(BuildAction(action.Id, action.Name, NewActionDialog.NameOf(action.Kind)));
        foreach (var action in BuiltInActions.All) list.Children.Add(BuildAction(action.Id, action.Name, ""));
        if (IsExtra && gesture is null)
        {
            foreach (var role in ControlMap.ExtraRoles) list.Children.Add(BuildRole(role, isFree && role == own));
        }

        var page = Column(16, Heading(Title, 28));
        if (ControlMap.CanRun(control)) page.Children.Add(BuildTabs());
        if (gesture is { } chosen) page.Children.Add(Text(EffectOf(chosen), 16, Theme.Quiet));
        page.Children.AddRange([tools, new ScrollViewer { MaxHeight = gesture is null ? 340 : 300, Content = list }]);
        return page;
    }

    private StackPanel BuildTabs()
    {
        var tabs = Row(6, Tab("Press", "Press", gesture is null, () => App.Open(new ActionDialog(App, control))));
        if (Map.Allows(control, GestureKind.DoubleTap)) tabs.Children.Add(Tab(nameof(GestureKind.DoubleTap), "Double-tap", gesture?.Kind == GestureKind.DoubleTap, () => App.Open(new ActionDialog(App, control, new PadGesture(GestureKind.DoubleTap, control)))));
        if (Map.Allows(control, GestureKind.Hold)) tabs.Children.Add(Tab(nameof(GestureKind.Hold), "Hold", gesture?.Kind == GestureKind.Hold, () => App.Open(new ActionDialog(App, control, new PadGesture(GestureKind.Hold, control)))));
        if (Map.Allows(control, GestureKind.Together)) tabs.Children.Add(Tab(nameof(GestureKind.Together), "With another", gesture?.Kind == GestureKind.Together, () => App.Open(new TogetherDialog(App, control))));
        return tabs;

        // The dot tells which ways of pressing it already have an action.
        ActionButton Tab(string id, string name, bool isChosen, Action open)
        {
            var isUsed = id == "Press" ? Map.ActionOf(control) is not null : Map.Gestures.Any(g => g.Gesture.Uses(control) && g.Gesture.Kind.ToString() == id);
            var tab = Button(TabPrefix + id, ButtonLook.Label, isUsed ? $"{name} •" : name, open, isUsed ? $"{name}, has an action" : name);
            tab.Padding = new Avalonia.Thickness(16, 7);
            tab.IsLit = isChosen;
            return tab;
        }
    }

    /// <summary>What a gesture changes about the button, since that is easy to miss until it annoys.</summary>
    private string EffectOf(PadGesture chosen)
    {
        var settings = App.Library.Current.Settings;
        return chosen.Kind switch
        {
            GestureKind.Hold => UsualHold is null ? "A short press acts when you let go." : $"Takes the place of “{UsualHold}”. A short press acts when you let go.",
            GestureKind.DoubleTap => $"One press then waits {Seconds(settings.DoubleTapMs)} s, in case a second one follows.",
            _ => $"Press both at once. Each on its own then waits {Seconds(settings.TogetherMs)} s.",
        };

        static string Seconds(double milliseconds) => (milliseconds / 1000).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    }

    private ControlMap Put(ControlMap map, string? action)
    {
        if (gesture is not { } g) return map.WithAction(control, action);
        var changed = map.WithGesture(g, action);
        if (ReferenceEquals(changed, map)) App.Toast($"There is room for {ControlMap.MostGestures} gestures");
        return changed;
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
        App.PickUp(ControllerWidget.PlaceOf(control));
    }

    private ActionButton BuildRole(PadControl role, bool isChosen)
    {
        var name = role == control && IsExtra ? "Nothing" : RoleTexts.Name(role);
        var button = !IsExtra ? "Usual" : role == control ? "" : ButtonNames.Of(Map.ControlFor(role), App.Library.Shown);
        return Choice(RolePrefix + role, Row(12, Text(name, 18), Text(button, 15, Theme.Quiet)), isChosen,
            () => Assign(App, control, m => IsExtra ? m.Assign(control, role) : m.WithAction(control, null)), button.Length > 0 ? $"{name}, {button}" : name);
    }

    private ActionButton BuildAction(string id, string name, string kind) =>
        Choice(ActionPrefix + id, Row(12, Text(name, 18), Text(kind, 15, Theme.Quiet)), Current == id, () => Assign(App, control, m => Put(m, id)), kind.Length > 0 ? $"{name}, {kind}" : name);
}
