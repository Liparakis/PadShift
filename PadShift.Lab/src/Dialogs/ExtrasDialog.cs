using Avalonia.Controls;
using PadShift.Core.Input;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Dialogs;

/// <summary>
///     Every paddle and extra button of a controller, however many there are. Pressing one on the controller finds
///     it.
/// </summary>
internal sealed class ExtrasDialog(AppWindow app, PadControl? first = null) : Screen(app) {
    private const string Prefix = "extra:";
    private UInt128 _down;

    private ControlMap Map => App.Library.Current.Settings.Controls;

    public override string Title => Texts.Of("extras.extra_buttons");

    public override string FirstFocus =>
        (first ?? App.Library.Shown.Extras.Cast<PadControl?>().FirstOrDefault()) is { } extra ? Prefix + extra : "add";

    // It can come from the page of one of its buttons, which is below it.
    public override void Back() {
        App.CloseDialog(toFront: true);
    }

    public override Control Build() {
        return Column(
            14, Heading(Title, 34),
            Text(
                App.Library.Shown.Extras.Count == 0
                    ? Texts.Of("extras.none_yet")
                    : Texts.Of("extras.press_one_on_your_controller"), 16, Theme.Quiet
            ), new ScrollViewer {
                MaxHeight = 400,
                Content = Column(6, [.. App.Library.Shown.Extras.Select(BuildExtra)])
            },
            Row(
                0,
                Button(
                    "add", ButtonLook.Action, Texts.Of("extras.add_a_button"), () => App.Open(new AddExtraDialog(App))
                )
            )
        );
    }

    public override void Live(in PadState reading) {
        var pressed = reading.Extras & ~_down;
        _down = reading.Extras;
        if (pressed != 0) App.Focus(Prefix + (PadControl.LeftPaddle1 + (int) UInt128.TrailingZeroCount(pressed)));
    }

    private ActionButton BuildExtra(PadControl extra) {
        var name = ButtonNames.Of(extra, App.Library.Shown);
        var does = App.Actions.NameFor(extra, Map) ?? RoleTexts.Of(extra, Map);
        return Choice(
            Prefix + extra, Row(14, Text(name, 18), Text(does, 15, Theme.Quiet)), false,
            () => App.Open(new ActionDialog(App, extra)), $"{name}: {does}"
        );
    }
}
