using Avalonia.Controls;
using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Core.Settings;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Dialogs;

/// <summary>Everything one button does: a line for each way of pressing it. Choosing a line changes it.</summary>
/// <param name="focused">The line to start on, such as the one that was just changed.</param>
internal sealed class ActionDialog(AppWindow app, PadControl control, string focused = ActionDialog.Prefix + "Press") : Shell.Screen(app)
{
    public const string Nothing = "Nothing";
    private const string Prefix = "when:";

    private ControllerType Type => App.Library.Shown;
    private ControlMap Map => App.Library.Current.Settings.Controls;
    private PadGesture DoubleTap => new(GestureKind.DoubleTap, control);
    private PadGesture Hold => new(GestureKind.Hold, control);

    public override string Title => ButtonNames.Of(control, Type);
    public override string FirstFocus => focused;

    public override Control Build()
    {
        var press = RoleTexts.Press(control, App.Library.Current, Type);
        var lines = Column(2, Line(Prefix + "Press", press.When, Map.ActionOf(control), IsExtra ? DoesNow() : press.What, () => Pick(null)));
        if (Map.Allows(control, GestureKind.DoubleTap)) lines.Children.Add(Line(Prefix + "DoubleTap", "Double-tap", Map.ActionOf(DoubleTap), Nothing, () => Pick(DoubleTap)));
        if (Map.Allows(control, GestureKind.Hold)) lines.Children.Add(Line(Prefix + "Hold", "Hold", Map.ActionOf(Hold), UsualHold, () => Pick(Hold)));
        else lines.Children.Add(new Border { Padding = new Avalonia.Thickness(14, 10), Child = Content("Hold", null, UsualHold, "Always") });
        foreach (var (gesture, action) in Map.Gestures.Where(g => g.Gesture.Kind == GestureKind.Together && g.Gesture.Uses(control)))
        {
            var other = gesture.Control == control ? gesture.With!.Value : gesture.Control;
            lines.Children.Add(Line(gesture.Id, $"With {ButtonNames.Of(other, Type)}", action, Nothing, () => Pick(gesture)));
        }

        var tools = Row(10);
        if (Map.Allows(control, GestureKind.Together)) tools.Children.Add(Button(Prefix + "Together", ButtonLook.Action, "Add a two-button press", () => App.Open(new TogetherDialog(App, control))));
        if (!IsExtra) tools.Children.Add(Button("move", ButtonLook.Action, "Swap with another", Move, "Swap with another button"));
        if (Map.RoleOf(control) == PadControl.Menu) tools.Children.Add(Button("menu", ButtonLook.Action, "Quick menu", () => App.Open(new QuickMenuDialog(App))));

        var head = Row(18, MarkOf(control), Column(3, Heading(Title, 26), Text("Choose a line to change it", 16, Theme.Quiet)));
        return Column(18, head, new ScrollViewer { MaxHeight = 360, Content = lines }, tools);
    }

    public override void Back()
    {
        if (IsExtra) App.Open(new ExtrasDialog(App, control));
        else App.CloseDialog(ControllerWidget.IdOf(control));
    }

    /// <summary>Opens the choice of an action for a gesture of a button, or for a plain press.</summary>
    public static void Pick(AppWindow app, PadControl control, PadGesture? gesture) => new ActionDialog(app, control).Pick(gesture);

    private bool IsExtra => PadControls.IsExtra(control);
    private string UsualHold => RoleTexts.Hold(control, App.Library.Current, Type) ?? Nothing;

    private void Pick(PadGesture? gesture) => App.Open(new ActionPickerDialog(App, SlotOf(gesture)));

    private ActionSlot SlotOf(PadGesture? gesture)
    {
        var press = RoleTexts.Press(control, App.Library.Current, Type);
        var current = gesture is { } g ? Map.ActionOf(g) : Map.ActionOf(control);
        var usual = gesture?.Kind == GestureKind.Hold ? UsualHold : gesture is null && !IsExtra ? press.What : Nothing;
        var line = gesture is null ? Prefix + "Press" : gesture.Value.Kind == GestureKind.Together ? gesture.Value.Id : Prefix + gesture.Value.Kind;
        return new ActionSlot(gesture is { } named ? ButtonNames.Of(named, Type) : $"{press.When} {Title}", () => MarkOf(gesture), current, usual, NoteOf(gesture), Put, () => Return(line))
        {
            Now = current is not null ? App.Actions.NameOf(current) : gesture is null && IsExtra ? DoesNow() : usual,
            Same = gesture is null && IsExtra ? [.. ControlMap.ExtraRoles.Select(SameAs)] : [],
        };

        void Put(string? action)
        {
            var isFull = false;
            Change(m =>
            {
                if (gesture is not { } to) return action is null && IsExtra ? m.Assign(control, control) : m.WithAction(control, action);
                var changed = m.WithGesture(to, action);
                isFull = ReferenceEquals(changed, m);
                return changed;
            }, line);
            if (isFull) App.Toast($"There is room for {ControlMap.MostGestures} gestures");
        }

        (string, string, string, bool, Action) SameAs(PadControl role) =>
            ("role:" + role, ButtonNames.Of(Map.ControlFor(role), Type), RoleTexts.Name(role), current is null && Map.RoleOf(control) == role, () => Change(m => m.Assign(control, role), line));
    }

    private void Change(Func<ControlMap, ControlMap> change, string line)
    {
        App.Library.Change("Button", p => p with { Settings = p.Settings with { Controls = change(p.Settings.Controls) } });
        Return(line);
    }

    private void Return(string line) => App.Open(new ActionDialog(App, control, line));

    // An extra button does the same as another button, or nothing.
    private string DoesNow() => Map.RoleOf(control) is var role && role == control ? Nothing : RoleTexts.Name(role);

    /// <summary>What a gesture changes about the button, since that is easy to miss until it annoys.</summary>
    private string? NoteOf(PadGesture? gesture)
    {
        var settings = App.Library.Current.Settings;
        return gesture?.Kind switch
        {
            GestureKind.Hold when UsualHold == Nothing => "Its press then acts when you let go",
            GestureKind.DoubleTap => $"Its press then waits {Seconds(settings.DoubleTapMs)} s for a second tap",
            GestureKind.Together => $"Press both at once. Each alone then waits {Seconds(settings.TogetherMs)} s",
            _ => null,
        };

        static string Seconds(double milliseconds) => (milliseconds / 1000).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    }

    private void Move()
    {
        App.CloseDialog(ControllerWidget.IdOf(control));
        App.PickUp(ControllerWidget.PlaceOf(control));
    }

    private Control MarkOf(PadGesture? gesture) => gesture?.With is null ? MarkOf(control) : Row(6, MarkOf(gesture.Value.Control), Text("+", 20), MarkOf(gesture.Value.With.Value));

    private GlyphView MarkOf(PadControl shown) => new(shown, Type.Symbols, 44) { VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };

    private ActionButton Line(string id, string when, string? action, string usual, Action press)
    {
        var name = action is null ? usual : App.Actions.NameOf(action);
        return Choice(id, Content(when, action, name, action is null && usual != Nothing ? "Usual" : ""), false, press, $"{when}: {name}");
    }

    private static Grid Content(string when, string? action, string name, string tag)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("170,34,Auto,*") };
        Add(Text(when, 17, Theme.Quiet), 0);
        if (action is not null) Add(new IconView(ActionIcons.PathOf(action), 22) { HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left }, 1);
        Add(Text(name, 18, name == Nothing ? Theme.Quiet : 1), 2);
        var label = Text(tag, 15, Theme.Quiet);
        label.Margin = new Avalonia.Thickness(12, 0, 0, 0);
        Add(label, 3);
        return row;

        void Add(Control part, int column)
        {
            Grid.SetColumn(part, column);
            row.Children.Add(part);
        }
    }
}
