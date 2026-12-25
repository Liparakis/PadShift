using Avalonia;
using Avalonia.Controls;
using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Dialogs;

/// <summary>
/// What can be set on the left, and every action on the right. The right side is always about one target on the left, which
/// stays softly filled. A direction moves it along with the focus. A pointer has to click, since it only passes over most of them.
/// </summary>
/// <param name="target">The ID of the target to start with.</param>
/// <param name="isChoosing">Whether to start among the actions.</param>
internal abstract class BindingBoard(AppWindow app, string target, bool isChoosing = false) : Shell.Screen(app)
{
    public const string Nothing = "Nothing";
    private const string ActionPrefix = "action:";

    // Where each group is, so all of them fit without scrolling. The user's own actions follow the texts.
    private static readonly ActionGroup[][] Columns =
        [[ActionGroup.Basics, ActionGroup.Browser], [ActionGroup.Windows, ActionGroup.Sound], [ActionGroup.Editing], [ActionGroup.PadShift]];

    private string _focused = target;
    private bool _isMoving;

    protected string Target { get; set; } = target;

    public override double Width => 1240;
    public override string FirstFocus => isChoosing ? FirstAction : Target;

    private string FirstAction => ActionPrefix + (Shown(SlotOf(Target)) ?? BuiltInActions.All[0].Id);

    protected abstract bool IsTarget(string id);
    protected abstract ActionSlot SlotOf(string target);
    protected abstract Control BuildTargets();

    /// <summary>Leaves the board.</summary>
    protected abstract void Leave();

    public override Control Build()
    {
        var page = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 26 };
        var actions = BuildActions(SlotOf(Target));
        Grid.SetColumn(actions, 1);
        page.Children.Add(BuildTargets());
        page.Children.Add(actions);
        return page;
    }

    public override bool Handle(AppCommand command, string focus)
    {
        _isMoving = command <= AppCommand.Right;
        return false;
    }

    public override void Focused(string id)
    {
        var (from, isMoving) = (_focused, _isMoving);
        (_focused, _isMoving) = (id, false);
        if (!isMoving) return;

        // Coming back from the actions must not change what they are for.
        if (IsAction(from) && !IsAction(id)) App.Focus(Target);
        else if (IsTarget(id) && id != Target)
        {
            Target = id;
            App.Draw(id);
        }
    }

    public override void Back()
    {
        if (IsAction(_focused)) App.Draw(Target);
        else Leave();
    }

    /// <summary>Goes on to the actions for a target.</summary>
    protected void Choose(string id)
    {
        Target = id;
        App.Draw(FirstAction);
    }

    /// <summary>What a step of making an action is for.</summary>
    public static Control Header(ActionSlot slot, string step)
    {
        var texts = Column(3, Heading(step, 26), Text($"For: {slot.Title}", 16, Theme.Quiet));
        return Row(18, slot.Mark(), texts);
    }

    // Everything on the right.
    private static bool IsAction(string id) => id.StartsWith(ActionPrefix, StringComparison.Ordinal) || id is "new" or "usual" or "edit";

    private static string? Shown(ActionSlot slot) => slot.Current ?? slot.UsualAction;

    private StackPanel BuildActions(ActionSlot slot)
    {
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), MinHeight = 56 };
        head.Children.Add(Column(2, Heading(slot.Title, 24), Text(slot.Note is null ? $"Now: {slot.Now}" : $"Now: {slot.Now}. {slot.Note}", 15, Theme.Quiet)));
        var tools = Row(8);
        tools.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top;
        if (App.Actions.Find(slot.Current) is { } own) tools.Children.Add(Button("edit", ButtonLook.Action, $"Edit {own.Name}", () => App.Open(new EditActionDialog(App, slot, own.Id))));
        if (slot.Reset is { } reset) tools.Children.Add(Button("usual", ButtonLook.Action, reset, () => slot.Put(null)));
        Grid.SetColumn(tools, 1);
        head.Children.Add(tools);

        var places = ActionPlaces.Find(App.Library.Current.Settings.Controls, ControllerArt.Spots.Select(ControllerWidget.ClickOf).Concat(App.Library.Shown.Extras));
        var board = new Grid { ColumnDefinitions = new ColumnDefinitions("0.95*,1.02*,1.2*,1.15*"), ColumnSpacing = 6 };
        for (var i = 0; i < Columns.Length; i++)
        {
            var column = Column(0);
            foreach (var group in Columns[i])
            {
                column.Children.Add(Section(NameOf(group), column.Children.Count == 0));
                foreach (var action in BuiltInActions.All.Where(a => a.Group == group && a.Id != slot.Hidden)) column.Children.Add(Tile(slot, action.Id, places));
            }

            if (Columns[i].Contains(ActionGroup.Editing)) AddOwn(column, slot, places);
            Grid.SetColumn(column, i);
            board.Children.Add(column);
        }

        return Column(6, head, new ScrollViewer { MaxHeight = 556, Content = board });
    }

    private void AddOwn(StackPanel column, ActionSlot slot, ILookup<string, PadControl> places)
    {
        column.Children.Add(Section("Your own", false));
        if (slot.Current is { } id && App.Actions.IsMissing(id)) column.Children.Add(Tile(slot, id, places));
        foreach (var action in App.Actions.All.Where(a => !slot.IsStep || a.Kind != ActionKind.Sequence)) column.Children.Add(Tile(slot, action.Id, places));
        column.Children.Add(Compact(Button("new", ButtonLook.Item, Face(Icons.Add, "Make your own"), () => App.Open(new NewActionDialog(App, slot)), "Make your own action: a shortcut, an app, a website, a script, or several in a row")));
    }

    private static string NameOf(ActionGroup group) => group switch
    {
        ActionGroup.Basics => "Basics",
        ActionGroup.Sound => "Sound and media",
        ActionGroup.Windows => "Windows",
        ActionGroup.Editing => "Text",
        ActionGroup.Browser => "Browser",
        _ => "PadShift",
    };

    private static TextBlock Section(string name, bool isFirst)
    {
        var text = Text(name, 14, Theme.Quiet);
        text.Margin = new Thickness(10, isFirst ? 4 : 14, 0, 4);
        return text;
    }

    // Shows the buttons that do it already, so the list is also an overview.
    private ActionButton Tile(ActionSlot slot, string id, ILookup<string, PadControl> places)
    {
        const int most = 2;
        var (name, isChosen, buttons) = (App.Actions.NameOf(id), id == Shown(slot), places[id].ToList());
        var face = Face(ActionIcons.PathOf(id), name);
        Control end = isChosen ? new IconView(Icons.Tick, 18, weight: 2.4) : Row(3, [.. buttons.Take(most).Select(b => new GlyphView(b, App.Library.Shown.Symbols, 16) { Opacity = Theme.Quiet })]);
        Grid.SetColumn(end, 2);
        face.Children.Add(end);
        var label = buttons.Count == 0 ? name : $"{name}, on {string.Join(" and ", buttons.Select(b => ButtonNames.Of(b, App.Library.Shown)))}";
        return Compact(new ActionButton(ActionPrefix + id, ButtonLook.Item, Theme, face, () => slot.Put(id == slot.UsualAction ? null : id), label) { IsChosen = isChosen });
    }

    private static Grid Face(string icon, string name)
    {
        var text = Text(name, 15);
        text.TextWrapping = Avalonia.Media.TextWrapping.NoWrap;
        text.TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis;
        Grid.SetColumn(text, 1);
        return new Grid { ColumnDefinitions = new ColumnDefinitions("29,*,Auto"), Children = { new IconView(icon, 19) { HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left }, text } };
    }

    private static ActionButton Compact(ActionButton button)
    {
        (button.Padding, button.CornerRadius, button.HorizontalAlignment) = (new Thickness(10, 6), new CornerRadius(10), Avalonia.Layout.HorizontalAlignment.Stretch);
        return button;
    }
}
