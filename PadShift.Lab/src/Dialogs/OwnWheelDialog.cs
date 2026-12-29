using Avalonia.Controls;
using Avalonia.Layout;
using PadShift.Core.Actions;
using PadShift.Core.Settings;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>A wheel the user made, as it looks while it is open, with the actions for its slices.</summary>
/// <param name="slot">Where the wheel was opened from, and what to go back to.</param>
/// <remarks>Each choice is saved at once, as in <see cref="QuickMenuDialog" />.</remarks>
internal sealed class OwnWheelDialog(AppWindow app, ActionSlot slot, string id, int place = 0)
    : BindingBoard(app, Prefix + place) {
    private const string Prefix = "place:";

    public override string Title => App.Actions.Find(id)?.Name ?? "";
    public override string Tab => Pages.Menu;

    private QuickMenuLayout Wheel => QuickMenuLayout.Parse(App.Actions.Find(id)?.Target) ?? QuickMenuLayout.Empty;

    protected override bool IsTarget(string target) {
        return target.StartsWith(Prefix, StringComparison.Ordinal);
    }

    protected override void Leave() {
        App.Back();
    }

    public override object Identity => (GetType(), id);

    protected override ActionSlot SlotOf(string target) {
        var at = PlaceOf(target);
        var current = Wheel.Actions[at];
        return new ActionSlot(
            $"{Title}, {QuickMenuDialog.WayOf(at).ToLowerInvariant()}", () => new WheelMark(at), current, action => {
                App.Actions.Change(id, Wheel.With(at, action).ToString());
                Open();
            }, Open
        ) {
            Now = current is null ? Nothing : App.Actions.NameOf(current),
            CanClear = current is not null,
            MostLevel = CustomAction.WheelLevel - 1
        };

        void Open() {
            App.Open(new OwnWheelDialog(App, slot, id, at));
        }
    }

    protected override double TargetsWidth => WheelView.SideIn(App);

    protected override Control BuildTargets() {
        var wheel = new WheelView(
            Wheel, App.Actions.NameOf, App.Library.Shown.Symbols, App.Library.Current.Settings.Controls,
            PlaceOf(Target), (at, outline) => {
                var name = Wheel.Actions[at] is { } action ? App.Actions.NameOf(action) : Texts.Of("quick_menu.empty");
                return new ActionButton(
                    Prefix + at, ButtonLook.Spot, Theme, "", () => Choose(Prefix + at),
                    $"{QuickMenuDialog.WayOf(at)}: {name}"
                ) { Outline = outline };
            }, TargetsWidth
        );
        var name = Heading(Title, 26);
        var hint = Text(Texts.Of("own_wheel.opens_from_where_you_put"), 16, Theme.Quiet);
        foreach (var line in new Control[] { name, hint }) line.HorizontalAlignment = HorizontalAlignment.Center;
        return Column(12, name, wheel, hint);
    }

    private static int PlaceOf(string target) {
        return target[^1] - '0';
    }
}
