using Avalonia.Controls;
using PadShift.Core.Actions;
using PadShift.Core.Session;
using PadShift.Lab.Shell;
using PadShift.Lab.Studio;

namespace PadShift.Lab.Dialogs;

/// <summary>What a piece of a design does when it is pressed.</summary>
/// <param name="put">Gives it an action, or none.</param>
/// <param name="back">Goes back to the design.</param>
internal sealed class PieceActionDialog(AppWindow app, Element element, Action<string?> put, Action back)
    : BindingBoard(app, PieceId, true) {
    private const string PieceId = "does";

    public override string Title => Texts.Of("design.what_it_does");

    protected override bool IsTarget(string id) {
        return id == PieceId;
    }

    protected override void Leave() {
        back();
    }

    protected override ActionSlot SlotOf(string target) {
        return new ActionSlot(
            Title, () => new IconView(Icons.Add, 28), element.Action, chosen => {
                put(chosen);
                back();
            }, () => App.Open(new PieceActionDialog(App, element, put, back))
        ) {
            Now = element.Action is { } action
                ? App.Actions.NameOf(action)
                : Nothing, CanClear = element.Action is not null,
            Hidden = BuiltInActions.Nothing
        };
    }

    protected override Control BuildTargets() {
        var now = element.Action is { } action ? App.Actions.NameOf(action) : Texts.Of("own_button.no_action_yet");
        var side = Column(
            16, Heading(Title, 34), Text(Texts.Of("design.choose_an_action"), 16, Theme.Quiet),
            Word(PieceId, null, now, () => Choose(PieceId))
        );
        side.Width = TargetsWidth;
        return side;
    }
}
