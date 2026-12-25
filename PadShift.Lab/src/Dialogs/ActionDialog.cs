using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Dialogs;

/// <summary>Everything one button does: a card for each way of pressing it, and the actions to choose from.</summary>
/// <param name="target">The card to start with: <c>when:</c> and the way of pressing, or the ID of a pair of buttons.</param>
internal sealed class ActionDialog(AppWindow app, PadControl control, string target = ActionDialog.Prefix + "Press", bool isChoosing = false) : BindingBoard(app, target, isChoosing)
{
    private const string Prefix = "when:";
    private const string Pair = Prefix + "Together";
    private const double Side = 296;

    private ControllerType Type => App.Library.Shown;
    private ControlMap Map => App.Library.Current.Settings.Controls;
    private bool IsExtra => PadControls.IsExtra(control);

    public override string Title => ButtonNames.Of(control, Type);

    protected override bool IsTarget(string id) => id != Pair && (id.StartsWith(Prefix, StringComparison.Ordinal) || PadGesture.Find(id) is not null);

    // Nothing is left of the cards. Without this, the focus would slip to a narrower button below them.
    public override bool Handle(AppCommand command, string focus) => command == AppCommand.Left && IsTarget(focus) || base.Handle(command, focus);

    protected override Control BuildTargets()
    {
        var cards = Column(4, Card(Prefix + "Press"));
        if (Map.Allows(control, GestureKind.DoubleTap)) cards.Children.Add(Card(Prefix + "DoubleTap"));
        if (Map.Allows(control, GestureKind.Hold)) cards.Children.Add(Card(Prefix + "Hold"));
        else cards.Children.Add(new Border { Padding = new Thickness(14, 9), Child = Column(1, Text("Hold", 14, Theme.Quiet), Text($"{UsualHold}, always", 17)) });

        // A pair that was just chosen has no action yet.
        var pairs = Map.Gestures.Select(g => g.Gesture).Where(g => g.Kind == GestureKind.Together && g.Uses(control)).ToList();
        if (PadGesture.Find(Target) is { Kind: GestureKind.Together } chosen && !pairs.Contains(chosen)) pairs.Add(chosen);
        foreach (var pair in pairs) cards.Children.Add(Card(pair.Id));

        var side = Column(16, Row(16, MarkOf(control), Heading(Title, 28)), new ScrollViewer { MaxHeight = 340, Content = cards });
        if (Map.Allows(control, GestureKind.Together)) side.Children.Add(Row(0, Button(Pair, ButtonLook.Action, "Add a second button", () => App.Open(new TogetherDialog(App, control)))));
        if (Map.RoleOf(control) == PadControl.Menu) side.Children.Add(Row(0, Button("menu", ButtonLook.Action, "Change the quick menu", () => App.Open(new QuickMenuDialog(App)))));
        side.Children.Add(IsExtra
            ? Buttons("Or do the same as", ControlMap.ExtraRoles.Select(r => ("role:" + r, Map.ControlFor(r), Map.ActionOf(control) is null && Map.RoleOf(control) == r, (Action)(() => Change(m => m.Assign(control, r), Prefix + "Press")))))
            : Buttons("Switch places with", ControlMap.SameKind(Place).Where(o => o != Place).Select(o => ("trade:" + o, o, false, (Action)(() => Trade(o))))));
        side.Width = Side;
        return side;
    }

    protected override void Leave()
    {
        if (IsExtra) App.Open(new ExtrasDialog(App, control));
        else App.CloseDialog(ControllerWidget.IdOf(control));
    }

    protected override ActionSlot SlotOf(string target)
    {
        var gesture = GestureOf(target);
        var press = RoleTexts.Press(control, App.Library.Current, Type);
        var usual = gesture?.Kind == GestureKind.Hold ? UsualHold : gesture is not null ? Nothing : IsExtra ? Map.RoleOf(control) == control ? Nothing : RoleTexts.Name(Map.RoleOf(control)) : press.What;
        var current = gesture is { } g ? Map.ActionOf(g) : Map.ActionOf(control);
        var isChanged = current is not null || gesture is null && IsExtra && usual != Nothing;
        return new ActionSlot(gesture is { } named ? ButtonNames.Of(named, Type) : $"{press.When} {Title}", () => MarkOf(gesture), current, Put, () => App.Open(new ActionDialog(App, control, target)))
        {
            Now = current is null ? usual : App.Actions.NameOf(current),
            UsualAction = gesture?.Kind == GestureKind.Hold ? ActionPlaces.UsualHold(control, Map) : gesture is null && !IsExtra ? ActionPlaces.UsualPress(Map.JobOf(control)) : null,
            Reset = !isChanged ? null : usual == Nothing || IsExtra && gesture is null ? "Clear" : $"Back to {usual}",
            Note = current is null ? NoteOf(gesture) : null,
        };

        void Put(string? action)
        {
            var isFull = false;
            Change(m =>
            {
                if (gesture is not { } to) return action is null && IsExtra ? m.Assign(control, control) : m.WithAction(control, action);
                var changed = m.WithGesture(to, action);
                isFull = action is not null && ReferenceEquals(changed, m);
                return changed;
            }, target);
            if (isFull) App.Toast($"There is room for {ControlMap.MostGestures} gestures");
        }
    }

    // A stick is swapped as a whole, and its click goes along.
    private PadControl Place => ControllerWidget.PlaceOf(control);
    private string UsualHold => RoleTexts.Hold(control, App.Library.Current, Type) ?? Nothing;

    private PadGesture? GestureOf(string target) => target switch
    {
        Prefix + "Press" => null,
        Prefix + "DoubleTap" => new PadGesture(GestureKind.DoubleTap, control),
        Prefix + "Hold" => new PadGesture(GestureKind.Hold, control),
        _ => PadGesture.Find(target),
    };

    private void Change(Func<ControlMap, ControlMap> change, string line)
    {
        App.Library.Change("Button", p => p with { Settings = p.Settings with { Controls = change(p.Settings.Controls) } });
        App.Open(new ActionDialog(App, control, line));
    }

    private void Trade(PadControl other)
    {
        Change(m => m.Assign(Place, m.RoleOf(other)), Prefix + "Press");
        App.Focus("trade:" + other);
        App.Toast($"{ButtonNames.Of(Place, Type)} and {ButtonNames.Of(other, Type)} switched everything they do");
    }

    /// <summary>What a gesture changes about the button, since that is easy to miss until it annoys.</summary>
    private string? NoteOf(PadGesture? gesture)
    {
        var settings = App.Library.Current.Settings;
        return gesture?.Kind switch
        {
            GestureKind.Hold when UsualHold == Nothing => "With an action here, a press acts when you let go",
            GestureKind.DoubleTap => $"With an action here, a press waits {Seconds(settings.DoubleTapMs)} s for a second tap",
            GestureKind.Together => $"With an action here, each button alone waits {Seconds(settings.TogetherMs)} s",
            _ => null,
        };

        static string Seconds(double milliseconds) => (milliseconds / 1000).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    }

    private Control MarkOf(PadGesture? gesture) => gesture?.With is null ? MarkOf(control) : Row(6, MarkOf(gesture.Value.Control), Text("+", 20), MarkOf(gesture.Value.With.Value));

    private GlyphView MarkOf(PadControl shown) => new(shown, Type.Symbols, 44) { VerticalAlignment = VerticalAlignment.Center };

    private ActionButton Card(string id)
    {
        var slot = SlotOf(id);
        var gesture = GestureOf(id);
        var when = gesture switch
        {
            null => RoleTexts.Press(control, App.Library.Current, Type).When,
            { Kind: GestureKind.DoubleTap } => "Double-tap",
            { Kind: GestureKind.Hold } => "Hold",
            { } pair => $"With {ButtonNames.Of(pair.Control == control ? pair.With!.Value : pair.Control, Type)}",
        };
        var does = Row(9);
        if ((slot.Current ?? slot.UsualAction) is { } action) does.Children.Add(new IconView(ActionIcons.PathOf(action), 20));
        does.Children.Add(Text(slot.Now, 17, slot.Now == Nothing ? Theme.Quiet : 1));
        var face = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { Column(2, Text(when, 14, Theme.Quiet), does) } };
        if (id == Target)
        {
            var arrow = new IconView("M9 5L16 12L9 19", 18);
            Grid.SetColumn(arrow, 1);
            face.Children.Add(arrow);
        }

        return new ActionButton(id, ButtonLook.Item, Theme, face, () => Choose(id), $"{when}: {slot.Now}") { IsOpen = id == Target, Padding = new Thickness(14, 9), HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    private StackPanel Buttons(string title, IEnumerable<(string Id, PadControl Shown, bool IsUsed, Action Press)> buttons)
    {
        var row = new WrapPanel();
        foreach (var (id, shown, isUsed, press) in buttons)
        {
            var name = ButtonNames.Of(shown, Type);
            var button = new ActionButton(id, ButtonLook.Part, Theme, new GlyphView(shown, Type.Symbols, 24), press, $"{title} {name}: {RoleTexts.Of(shown, Map)}") { Width = 46, Height = 42, CornerRadius = new CornerRadius(12), IsOpen = isUsed, IsChosen = isUsed };
            ToolTip.SetTip(button, $"{name}: {RoleTexts.Of(shown, Map)}");
            row.Children.Add(button);
        }

        return Column(4, Text(title, 14, Theme.Quiet), row);
    }
}
