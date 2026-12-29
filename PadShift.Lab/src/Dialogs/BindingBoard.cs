using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>
///     What can be set on the left, and every action on the right. The right side is always about one target on the
///     left,
///     which
///     stays softly filled. A direction moves it along with the focus. A pointer has to click, since it only passes
///     over
///     most of them.
/// </summary>
/// <param name="target">The ID of the target to start with.</param>
/// <param name="isChoosing">Whether to start among the actions.</param>
internal abstract class BindingBoard(AppWindow app, string target, bool isChoosing = false) : Screen(app) {
    private const string ActionPrefix = "action:";

    // Only for finding faults, so nobody has to wonder about them. They can still be used where they already are.
    private static readonly string[] Uncommon = [BuiltInActions.DeveloperView, BuiltInActions.MarkMoment];
    // The dot of an action that is in use, and the space before it.
    private const double Mark = 6, MarkGap = 10;
    private double _mostText = double.PositiveInfinity;
    private string _focused = target;

    // The direction that is moving the focus right now, or null.
    private AppCommand? _way;
    public static string Nothing => Texts.Of("binding_board.nothing");
    public static string Own => Texts.Of("binding_board.your_own");

    protected string Target { get; set; } = target;
    public override string FirstFocus => isChoosing ? FirstAction : Target;

    private string FirstAction => ActionPrefix + (Shown(SlotOf(Target)) ?? BuiltInActions.Click);

    public override bool IsPage => true;
    public override string Tab => Pages.Controller;

    protected abstract bool IsTarget(string id);
    protected abstract ActionSlot SlotOf(string target);
    protected abstract Control BuildTargets();

    /// <summary>How wide the left side is.</summary>
    protected virtual double TargetsWidth => Math.Min(420, Pages.BodyOf(App).Width);

    /// <summary>Whether an action is in use beside the chosen target, which gets a dot.</summary>
    protected virtual bool IsUsedBeside(string action) {
        return false;
    }

    /// <summary>Leaves the board.</summary>
    protected abstract void Leave();

    public override bool Handle(AppCommand command, string focus) {
        _way = command <= AppCommand.Right ? command : null;
        // One that leads nowhere must not count for what the pointer goes to next.
        Dispatcher.UIThread.Post(() => _way = null);
        if (command == AppCommand.New) {
            // The pointer can be on another one than the one that is chosen.
            Clear(IsTarget(focus) ? focus : Target);
            return true;
        }

        return Pages.Handle(App, command, Tab);
    }

    public override void Focused(string id) {
        var (from, way) = (_focused, _way);
        (_focused, _way) = (id, null);
        if (way is null) return;

        // Only left leaves the actions, and that must not change what they are for.
        // Up goes to the tabs.
        if (way == AppCommand.Up && IsAction(from) && !IsTarget(id)) return;
        if (IsAction(from) && !IsAction(id)) App.Focus(way == AppCommand.Left ? Target : from);
        else if (IsTarget(id) && id != Target) {
            Target = id;
            App.Draw(id);
        }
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

    // Takes away what the target does. What it does without that, if anything, comes back.
    private void Clear(string target) {
        if (SlotOf(target) is { CanClear: true } slot) slot.Put(null);
    }

    /// <summary>What a step of making an action is for.</summary>
    public static Control Header(ActionSlot slot, string step) {
        var texts = Column(3, Heading(step, 26), Text(Texts.Of("binding_board.for", slot.Title), 16, Theme.Quiet));
        return Row(18, slot.Mark(), texts);
    }

    // Everything on the right.
    private static bool IsAction(string id) {
        return id.StartsWith(ActionPrefix, StringComparison.Ordinal) || id is "new" or "edit";
    }

    private static string? Shown(ActionSlot slot) {
        return slot.Current ?? slot.UsualAction;
    }

    public override Control Build() {
        var slot = SlotOf(Target);
        List<Hint> hints = [new(PadControl.A, Texts.Of("stage.change"), () => Choose(Target))];
        if (slot.CanClear) hints.Add(new Hint(PadControl.Y, Texts.Of("common.clear"), () => Clear(Target)));
        hints.Add(new Hint(PadControl.B, Texts.Of("stage.back"), Leave));
        var page = Pages.Build(App, Tab, hints);
        var create = Word(
            "new", Icons.Add, Texts.Of("binding_board.make_your_own"), () => App.Open(new NewActionDialog(App, slot))
        );
        var (body, view) = (Pages.BodyOf(App), App.Room.View);
        var columns = ActionList.ColumnsIn(body.Width - TargetsWidth - ActionList.Gap, view);
        // Without room for a column beside them, the actions go below.
        var isBelow = columns == 0;
        var room = isBelow ? body.Width - 20 : body.Width - TargetsWidth - ActionList.Gap;
        if (isBelow) columns = Math.Max(1, ActionList.ColumnsIn(room, view));
        // What is beside the text in its row.
        _mostText = ActionList.WidthOf(columns, room, view) - 36 * view.TextFactor;
        var list = ActionList.Build(
            columns, room, view, id =>
                id != slot.Hidden && (id == slot.Current || !Uncommon.Contains(id)), id => BuildWord(slot, id),
            OwnIds(slot).Select(id => BuildWord(slot, id)).Append(create)
        );
        _mostText = double.PositiveInfinity;
        var left = isBelow ? body.X : body.X + TargetsWidth + ActionList.Gap;
        if (isBelow) Pages.Place(page, Scroll(Column(28, BuildTargets(), list), body.Height), body.X, body.Y);
        else {
            Pages.Place(
                page, new ScrollViewer { MaxHeight = body.Height, Content = BuildTargets() }, body.X, body.Y
            );
            Pages.Place(page, Scroll(list, body.Height), left, body.Y);
        }

        // About the chosen target, below everything that can be put there.
        var tools = Row(22);
        if (App.Actions.Find(slot.Current) is { } own)
            tools.Children.Add(
                Word(
                    "edit", null, Texts.Of("binding_board.edit", own.Name),
                    () => App.Open(new EditActionDialog(App, slot, own.Id))
                )
            );
        if (slot.Note is { } note) {
            var text = Text(note, 15, Theme.Quiet);
            text.MaxWidth = Math.Max(120, body.Right - left - 330 * view.TextFactor);
            tools.Children.Add(text);
        }

        Pages.PlaceNote(App, page, tools, left);
        return page;
    }

    private ActionButton BuildWord(ActionSlot slot, string id) {
        return Word(
            ActionPrefix + id, ActionIcons.PathOf(id), App.Actions.NameOf(id),
            () => slot.Put(id == slot.UsualAction ? null : id), id == Shown(slot), IsUsedBeside(id)
        );
    }

    /// <summary>A plain word that lights up, for a page.</summary>
    /// <param name="isMarked">Whether it gets a dot, for one that is in use somewhere else.</param>
    protected ActionButton Word(
        string id, string? icon, string name, Action press, bool isChosen = false, bool isMarked = false
    ) {
        var text = Text(name, 15);
        (text.TextWrapping, text.TextTrimming, text.MaxWidth) =
            (TextWrapping.NoWrap, TextTrimming.CharacterEllipsis,
                _mostText - (isMarked ? Mark + MarkGap : 0) * App.Room.View.TextFactor);
        var word = Row(10, text);
        if (icon is not null) word.Children.Insert(0, new IconView(icon, 17));
        if (isMarked && !isChosen) word.Children.Add(
            new Border { Width = Mark, Height = Mark, CornerRadius = new CornerRadius(3), Background = Theme.Accent }
        );
        return new ActionButton(
            id, ButtonLook.Quiet, Theme, word, press,
            isMarked && !isChosen ? Texts.Of("binding_board.in_use", name) : name
        ) {
            LightsUp = true, RestOpacity = isMarked ? 1 : 0.74, IsChosen = isChosen,
            Height = App.Room.View.Row(ActionList.RowHeight),
            Padding = new Thickness(8, 0, 1, 0), CornerRadius = Theme.Round(6),
            HorizontalContentAlignment = HorizontalAlignment.Left
        };
    }

    private IEnumerable<string> OwnIds(ActionSlot slot) {
        return (slot.Current is { } id && App.Actions.IsMissing(id) ? [id] : Array.Empty<string>()).Concat(
            App.Actions.All.Where(a => a.Level <= slot.MostLevel).Select(a => a.Id)
        );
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
}
