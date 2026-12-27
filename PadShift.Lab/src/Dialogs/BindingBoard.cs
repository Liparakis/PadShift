using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>
///     What can be set on the left, and every action on the right. The right side is always about one target on the left,
///     which
///     stays softly filled. A direction moves it along with the focus. A pointer has to click, since it only passes over
///     most of them.
/// </summary>
/// <param name="target">The ID of the target to start with.</param>
/// <param name="isChoosing">Whether to start among the actions.</param>
internal abstract class BindingBoard(AppWindow app, string target, bool isChoosing = false) : Screen(app) {
    private const string ActionPrefix = "action:";

    private const string GroupPrefix = "group:";
    private const int TilesPerRow = 3;

    // What most people want on a button. It is shown first, so most never need another group.
    private static readonly string[] PopularIds = [
        BuiltInActions.Click, BuiltInActions.RightClick, BuiltInActions.Back, "padshift:copy", "padshift:paste",
        "padshift:undo", BuiltInActions.Keyboard,
        BuiltInActions.StartMenu, BuiltInActions.OpenWindows, "padshift:play_pause", "padshift:volume_up",
        "padshift:volume_down"
    ];

    // Only for finding faults, so nobody has to wonder about them. They can still be used where they already are.
    private static readonly string[] Uncommon = [BuiltInActions.DeveloperView, BuiltInActions.MarkMoment];
    private static readonly string[] Groups = [Popular, .. Enum.GetValues<ActionGroup>().Select(NameOf), Own];

    private string _focused = target;

    // The group the user went to, or null for the one with the current action.
    private string? _group;

    // The direction that is moving the focus right now, or null.
    private AppCommand? _way;
    public static string Nothing => Texts.Of("binding_board.nothing");
    private static string Popular => Texts.Of("binding_board.popular");
    public static string Own => Texts.Of("binding_board.your_own");

    protected string Target {
        get;
        set {
            field = value;
            _group = null;
        }
    } = target;

    public override double Width => 1240;
    public override string FirstFocus => isChoosing ? FirstAction : Target;

    private string FirstAction => ActionPrefix + (Shown(SlotOf(Target)) ?? PopularIds[0]);

    /// <summary>In the lit style it fills the window, and every action is in sight.</summary>
    public override bool IsPage => Theme.Style.IsLit;

    /// <summary>The page it belongs to.</summary>
    protected virtual string Tab => Pages.Controller;

    protected abstract bool IsTarget(string id);
    protected abstract ActionSlot SlotOf(string target);
    protected abstract Control BuildTargets();

    /// <summary>Leaves the board.</summary>
    protected abstract void Leave();

    public override Control Build() {
        if (IsPage) return BuildPage();
        var page = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 26 };
        var actions = BuildActions(SlotOf(Target));
        Grid.SetColumn(actions, 1);
        page.Children.Add(BuildTargets());
        page.Children.Add(actions);
        return page;
    }

    public override bool Handle(AppCommand command, string focus) {
        _way = command <= AppCommand.Right ? command : null;
        if (IsPage) return Pages.Handle(App, command, Tab);
        if (command is not (AppCommand.PreviousWidget or AppCommand.NextWidget)) return false;
        var at = Array.IndexOf(Groups, _group ?? GroupOf(SlotOf(Target)));
        Go(Groups[(at + (command == AppCommand.NextWidget ? 1 : Groups.Length - 1)) % Groups.Length]);
        return true;
    }

    public override void Focused(string id) {
        var (from, way) = (_focused, _way);
        (_focused, _way) = (id, null);
        if (way is null) return;

        // Only left leaves the actions, and that must not change what they are for.
        // Up goes to the tabs.
        if (IsPage && way == AppCommand.Up && IsAction(from) && !IsTarget(id)) return;
        if (IsAction(from) && !IsAction(id)) App.Focus(way == AppCommand.Left ? Target : from);
        else if (IsTarget(id) && id != Target) {
            Target = id;
            App.Draw(id);
        } else if (id.StartsWith(GroupPrefix, StringComparison.Ordinal) && id != GroupPrefix + _group)
            Go(id[GroupPrefix.Length..]);
    }

    public override void Back() {
        if (IsAction(_focused)) App.Draw(Target);
        else Leave();
    }

    /// <summary>Goes on to the actions for a target.</summary>
    protected void Choose(string id) {
        Target = id;
        App.Draw(FirstAction);
    }

    /// <summary>What a step of making an action is for.</summary>
    public static Control Header(ActionSlot slot, string step) {
        var texts = Column(3, Heading(step, 26), Text(Texts.Of("binding_board.for", slot.Title), 16, Theme.Quiet));
        return Row(18, slot.Mark(), texts);
    }

    // Everything on the right.
    private static bool IsAction(string id) {
        return id.StartsWith(ActionPrefix, StringComparison.Ordinal) ||
               id.StartsWith(GroupPrefix, StringComparison.Ordinal) ||
               id is "new" or "usual" or "edit";
    }

    private static string? Shown(ActionSlot slot) {
        return slot.Current ?? slot.UsualAction;
    }

    private Canvas BuildPage() {
        var page = Pages.Build(
            App, Tab, new Hint(PadControl.A, Texts.Of("stage.change"), () => Choose(Target)),
            new Hint(PadControl.B, Texts.Of("stage.back"), Leave)
        );
        Pages.Place(page, BuildTargets(), Pages.Left, 88);
        var slot = SlotOf(Target);
        var create = Word(
            "new", Icons.Add, Texts.Of("binding_board.make_your_own"), () => App.Open(new NewActionDialog(App, slot))
        );
        var list = ActionList.Build(
            id => id != slot.Hidden && (id == slot.Current || !Uncommon.Contains(id)), id => BuildWord(slot, id),
            IdsIn(Own, slot).Select(id => BuildWord(slot, id)).Append(create)
        );
        Pages.Place(page, Scroll(list, ActionList.Height), ActionList.Left, 84);

        // About the chosen target, below everything that can be put there.
        var tools = Row(22);
        if (App.Actions.Find(slot.Current) is { } own)
            tools.Children.Add(
                Word(
                    "edit", null, Texts.Of("binding_board.edit", own.Name),
                    () => App.Open(new EditActionDialog(App, slot, own.Id))
                )
            );
        if (slot.Reset is { } reset) tools.Children.Add(Word("usual", null, reset, () => slot.Put(null)));
        if (slot.Note is { } note) tools.Children.Add(Text(note, 14, Theme.Quiet));
        Pages.Place(page, tools, ActionList.Left, 670);
        return page;
    }

    private ActionButton BuildWord(ActionSlot slot, string id) {
        return Word(
            ActionPrefix + id, ActionIcons.PathOf(id), App.Actions.NameOf(id),
            () => slot.Put(id == slot.UsualAction ? null : id), id == Shown(slot)
        );
    }

    /// <summary>A plain word that lights up, for a page.</summary>
    protected ActionButton Word(string id, string? icon, string name, Action press, bool isChosen = false) {
        var text = Text(name, 15);
        text.TextWrapping = TextWrapping.NoWrap;
        return new ActionButton(
            id, ButtonLook.Quiet, Theme, icon is null ? text : Row(10, new IconView(icon, 17), text), press, name
        ) {
            LightsUp = true, RestOpacity = 0.78, IsChosen = isChosen, Height = ActionList.RowHeight,
            Padding = new Thickness(8, 0), CornerRadius = new CornerRadius(6),
            HorizontalContentAlignment = HorizontalAlignment.Left
        };
    }

    private StackPanel BuildActions(ActionSlot slot) {
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), MinHeight = 56 };
        head.Children.Add(
            Column(
                2, Heading(slot.Title, 24),
                Text(
                    slot.Note is null
                        ? Texts.Of("binding_board.now", slot.Now)
                        : Texts.Of("binding_board.now_2", slot.Now, slot.Note), 15, Theme.Quiet
                )
            )
        );
        var tools = Row(8);
        tools.VerticalAlignment = VerticalAlignment.Top;
        if (App.Actions.Find(slot.Current) is { } own) {
            tools.Children.Add(
                Button(
                    "edit", ButtonLook.Action, Texts.Of("binding_board.edit", own.Name),
                    () => App.Open(new EditActionDialog(App, slot, own.Id))
                )
            );
        }

        if (slot.Reset is { } reset)
            tools.Children.Add(Button("usual", ButtonLook.Action, reset, () => slot.Put(null)));
        Grid.SetColumn(tools, 1);
        head.Children.Add(tools);

        var group = _group ?? GroupOf(slot);
        // Another language can need a second line.
        var tabs = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        tabs.Children.AddRange(Groups.Select(g => BuildTab(g, g == group)));
        var board = new Grid
            { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 10, RowSpacing = 10 };
        var tiles = IdsIn(group, slot).Select(id => BuildTile(slot, id)).ToList();
        if (group == Own) {
            tiles.Add(
                Tile(
                    "new", Icons.Add, Texts.Of("binding_board.make_your_own"), false,
                    () => App.Open(new NewActionDialog(App, slot))
                )
            );
        }

        for (var i = 0; i < tiles.Count; i++) {
            if (i % TilesPerRow == 0) board.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Grid.SetRow(tiles[i], i / TilesPerRow);
            Grid.SetColumn(tiles[i], i % TilesPerRow);
            board.Children.Add(tiles[i]);
        }

        // As high as the largest group, so nothing jumps when the group changes.
        return Column(18, head, tabs, new ScrollViewer { Height = 322, Content = board });
    }

    private void Go(string group) {
        _group = group;
        App.Draw(GroupPrefix + group);
    }

    private ActionButton BuildTab(string group, bool isShown) {
        return new ActionButton(
            GroupPrefix + group, ButtonLook.Label, Theme, Text(group, 16, isShown ? 1 : Theme.Quiet), () => Go(group),
            group
        ) {
            Padding = new Thickness(14, 8), IsOpen = isShown, IsChosen = isShown
        };
    }

    private IEnumerable<string> IdsIn(string group, ActionSlot slot) {
        if (group == Popular) return PopularIds;
        if (group == Own) {
            return (slot.Current is { } id && App.Actions.IsMissing(id) ? [id] : Array.Empty<string>()).Concat(
                App.Actions.All.Where(a => !slot.IsStep || a.Kind != ActionKind.Sequence).Select(a => a.Id)
            );
        }

        return BuiltInActions.All.Where(a =>
            NameOf(a.Group) == group && a.Id != slot.Hidden && (a.Id == slot.Current || !Uncommon.Contains(a.Id))
        ).Select(a => a.Id);
    }

    private static string GroupOf(ActionSlot slot) {
        return Shown(slot) is not { } id || PopularIds.Contains(id) ? Popular :
            BuiltInActions.Find(id) is { } action ? NameOf(action.Group) : Own;
    }

    public static string NameOf(ActionGroup group) {
        return group switch {
            ActionGroup.Basics => Texts.Of("binding_board.basics"),
            ActionGroup.Sound => Texts.Of("binding_board.sound"),
            ActionGroup.Windows => Texts.Of("binding_board.windows"),
            ActionGroup.Editing => Texts.Of("binding_board.text"),
            ActionGroup.Browser => Texts.Of("binding_board.browser"),
            _ => "PadShift"
        };
    }

    private ActionButton BuildTile(ActionSlot slot, string id) {
        return Tile(
            ActionPrefix + id, ActionIcons.PathOf(id), App.Actions.NameOf(id), id == Shown(slot),
            () => slot.Put(id == slot.UsualAction ? null : id)
        );
    }

    private ActionButton Tile(string id, string icon, string name, bool isChosen, Action press) {
        var text = Text(name, 18);
        Grid.SetColumn(text, 1);
        var face = new Grid {
            ColumnDefinitions = new ColumnDefinitions("40,*,Auto"),
            Children = {
                new IconView(icon, 26) { HorizontalAlignment = HorizontalAlignment.Left }, text
            }
        };
        if (isChosen) {
            var tick = new IconView(Icons.Tick, 20, 2.4);
            Grid.SetColumn(tick, 2);
            face.Children.Add(tick);
        }

        return new ActionButton(id, ButtonLook.Item, Theme, face, press, name) {
            IsChosen = isChosen, IsFilled = true, MinHeight = 72, Padding = new Thickness(18, 10),
            CornerRadius = new CornerRadius(16), HorizontalAlignment = HorizontalAlignment.Stretch
        };
    }
}
