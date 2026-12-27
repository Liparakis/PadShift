using Avalonia.Controls;
using Avalonia.Layout;
using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Core.Settings;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>
///     Shows the quick menu of the current profile, or its second wheel, exactly as it looks while it is open, with
///     the actions for its slices.
/// </summary>
internal sealed class QuickMenuDialog(AppWindow app, int place = 0, bool isSecond = false)
    : BindingBoard(app, Prefix + place) {
    private const string Prefix = "place:";

    private QuickMenuLayout Menu =>
        isSecond ? App.Library.Current.Settings.SecondMenu : App.Library.Current.Settings.Menu;

    private QuickMenuLayout Usual => isSecond ? QuickMenuLayout.SecondDefault : QuickMenuLayout.Default;

    public override string Title => isSecond ? Texts.Of("common.second_wheel") : Texts.Of("common.quick_menu");

    /// <summary>Which way a place lies, for people who cannot see the drawing.</summary>
    public static string WayOf(int place) {
        return new[] {
            Texts.Of("quick_menu.up"), Texts.Of("quick_menu.up_right"), Texts.Of("quick_menu.right"),
            Texts.Of("quick_menu.down_right"), Texts.Of("quick_menu.down"), Texts.Of("quick_menu.down_left"),
            Texts.Of("quick_menu.left"), Texts.Of("quick_menu.up_left")
        }[place];
    }

    protected override string Tab => Pages.Menu;

    protected override bool IsTarget(string id) {
        return id.StartsWith(Prefix, StringComparison.Ordinal);
    }

    protected override void Leave() {
        App.CloseDialog();
    }

    protected override ActionSlot SlotOf(string target) {
        var at = PlaceOf(target);
        var current = Menu.Actions[at];
        return new ActionSlot(
            $"{Title}, {WayOf(at).ToLowerInvariant()}", () => new WheelMark(at), current, Put,
            () => App.Open(new QuickMenuDialog(App, at, isSecond))
        ) {
            // It is already open when a choice is made, so it cannot open itself.
            Now = current is null ? Nothing : App.Actions.NameOf(current),
            Reset = current is null ? null : Texts.Of("common.clear"),
            Hidden = isSecond ? BuiltInActions.SecondMenu : BuiltInActions.QuickMenu
        };

        void Put(string? action) {
            Change(Menu.With(at, action));
            App.Open(new QuickMenuDialog(App, at, isSecond));
        }
    }

    protected override Control BuildTargets() {
        var wheel = new WheelView(
            Menu, App.Actions.NameOf, App.Library.Shown.Symbols, App.Library.Current.Settings.Controls, PlaceOf(Target),
            (at, outline) => {
                var name = Menu.Actions[at] is { } action ? App.Actions.NameOf(action) : Texts.Of("quick_menu.empty");
                return new ActionButton(
                    Prefix + at, ButtonLook.Spot, Theme, "", () => Choose(Prefix + at), $"{WayOf(at)}: {name}"
                ) { Outline = outline };
            }, IsPage ? 430 : 344
        );
        if (IsPage) return Column(20, wheel, BuildWords());
        var side = Column(16, Column(4, BuildTop(), BuildHint()), wheel);
        var tools = Row(
            8, Button("done", ButtonLook.Action, Texts.Of("common.done"), Leave),
            Button(
                "other", ButtonLook.Action, isSecond ? Texts.Of("common.quick_menu") : Texts.Of("common.second_wheel"),
                () => App.Open(new QuickMenuDialog(App, 0, !isSecond))
            )
        );
        if (!Menu.Equals(Usual)) {
            tools.Children.Add(
                Button(
                    "reset", ButtonLook.Action, Texts.Of("quick_menu.reset_the_wheel"), Reset,
                    Texts.Of("quick_menu.bring_back_the_usual_actions")
                )
            );
        }

        side.Children.Add(tools);
        return side;
    }

    // How it opens, and what is about the whole wheel.
    private StackPanel BuildWords() {
        var words = Row(
            10, Word(
                "other", null, isSecond ? Texts.Of("common.quick_menu") : Texts.Of("common.second_wheel"),
                () => App.Open(new QuickMenuDialog(App, 0, !isSecond))
            ), Word("layout", null, Texts.Of("quick_menu.size_and_place"), OpenPlace)
        );
        if (!Menu.Equals(Usual)) words.Children.Add(Word("reset", null, Texts.Of("quick_menu.reset_the_wheel"), Reset));
        var hint = BuildHint();
        foreach (var line in new[] { hint, words }) line.HorizontalAlignment = HorizontalAlignment.Center;
        return Column(14, hint, words);
    }

    private void OpenPlace() {
        App.Open(new WheelPlaceDialog(App, () => App.Open(new QuickMenuDialog(App, PlaceOf(Target), isSecond))));
    }

    private Grid BuildTop() {
        var place = Button("layout", ButtonLook.Action, Texts.Of("quick_menu.size_and_place"), OpenPlace);
        Grid.SetColumn(place, 1);
        return new Grid
            { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { Heading(Title, 28), place } };
    }

    private static int PlaceOf(string id) {
        return id[^1] - '0';
    }

    private void Reset() {
        Change(Usual);
        App.Open(new QuickMenuDialog(App, 0, isSecond));
    }

    private void Change(QuickMenuLayout menu) {
        App.Library.Change(
            Title,
            p => p with {
                Settings = isSecond ? p.Settings with { SecondMenu = menu } : p.Settings with { Menu = menu }
            }
        );
    }

    private Control BuildHint() {
        return !isSecond
            ? Row(
                8, Text(Texts.Of("common.hold"), 16, Theme.Quiet), Glyph(PadControl.Menu),
                Text(Texts.Of("quick_menu.to_open_it"), 16, Theme.Quiet)
            )
            : Text(
                ApproveDialog.AllOf(App, App.Library.Current).Any(a => a.Action == BuiltInActions.SecondMenu)
                    ? Texts.Of("quick_menu.opens_from_where_you_put")
                    : Texts.Of("quick_menu.put_second_wheel_on_a"), 16, Theme.Quiet
            );
    }
}
