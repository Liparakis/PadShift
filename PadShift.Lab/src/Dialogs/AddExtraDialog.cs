using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using PadShift.Core.Input;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>
///     Adds an extra button by pressing the real one. A built-in controller type becomes the user's own controller
///     with that.
/// </summary>
internal sealed class AddExtraDialog(AppWindow app) : Screen(app) {
    private readonly TextBlock _note = Text("", 18);
    private readonly PressReader _reader = new();

    public override string Title => Texts.Of("add_extra.press_the_button_on_your");
    public override string FirstFocus => "cancel";

    public override bool IsRecording => true;

    public override void Back() {
        if (App.Library.Shown.Extras.Count > 0) App.Open(new ExtrasDialog(App));
        else App.CloseDialog("extras", true);
    }

    public override bool KeyPressed(Key key, KeyModifiers modifiers) {
        if (key == Key.Escape) Back();
        return key is not (Key.Enter or Key.Space or Key.Tab);
    }

    public override Control Build() {
        (_note.Parent as Panel)?.Children.Remove(_note);
        AutomationProperties.SetLiveSetting(_note, AutomationLiveSetting.Polite);
        _note.Text = App.Monitor.Device is null || App.Library.Shown != App.Library.Connected
            ? Texts.Of("add_extra.connect_this_controller_first")
            : Texts.Of("add_extra.waiting_for_a_paddle_or");
        return Column(
            20, Column(3, Heading(Title, 26), Text(Texts.Of("add_extra.it_is_added_as_soon"), 16, Theme.Quiet)), _note,
            Row(0, Button("cancel", ButtonLook.Action, Texts.Of("common.cancel"), Back))
        );
    }

    public override void Live(in PadState reading) {
        _reader.Read(reading);
        foreach (var control in _reader.Pressed) {
            if (PadControls.IsExtra(control) && !ControllerArt.SpotsOf(App.Library.Shown).Contains(control)) {
                if (!App.Library.Shown.Extras.Contains(control) && !Add(control)) return;
                App.Open(new ActionDialog(App, control));
                return;
            }

            _note.Text = Texts.Of("add_extra.that_is_which_is_already", ButtonNames.Of(control, App.Library.Shown));
        }

        if (_reader.Released.Contains(App.Library.Current.Settings.Controls.ControlFor(PadControl.B))) Back();
    }

    private bool Add(PadControl extra) {
        if (App.Monitor.Device is not { } device) return false;
        var known = App.Library.Controllers.Of(device);
        var controller = known.IsCustom
            ? ControllerType.Custom(device.Key, known.Name, known.Look, known.Extras.Append(extra))
            : ControllerType.Custom(device.Key, App.Library.Controllers.SuggestName(device.Name), device.Kind, [extra]);
        App.Library.SetUp(controller);
        App.Library.Connect(controller);
        return true;
    }
}
