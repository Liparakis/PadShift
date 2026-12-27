using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using PadShift.Core.Input;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Records a combo: hold the button, press the others in order, let go of the first one.</summary>
/// <remarks>The controller only records here. Circle alone, a mouse, or Escape leaves.</remarks>
internal sealed class ComboDialog(AppWindow app, PadControl starter) : Shell.Screen(app) {
    private readonly PressReader _reader = new();
    private readonly List<PadControl> _recorded = [];
    private readonly WrapPanel _shown = new() { MinHeight = 60 };
    private readonly TextBlock _note = Text("", 16, Theme.Quiet);

    private ControllerType Type => App.Library.Shown;
    private string Starter => ButtonNames.Of(starter, Type);

    public override string Title => Texts.Of("combo.hold_then_press_the_others", Starter);
    public override string FirstFocus => "cancel";

    public override void Back() => App.Open(new ActionDialog(App, starter));

    public override bool IsRecording => true;

    public override bool KeyPressed(Key key, KeyModifiers modifiers) {
        if (key == Key.Escape) Back();
        return key is not (Key.Enter or Key.Space or Key.Tab);
    }

    public override Control Build() {
        (_shown.Parent as Panel)?.Children.Remove(_shown);
        (_note.Parent as Panel)?.Children.Remove(_note);
        AutomationProperties.SetLiveSetting(_note, AutomationLiveSetting.Polite);
        Show(
            App.Monitor.Device is null
                ? Texts.Of("combo.connect_your_controller_first")
                : Texts.Of("combo.let_go_of_when_you", Starter)
        );
        return Column(
            20, Heading(Title, 26), _shown, _note,
            Row(0, Button("cancel", ButtonLook.Action, Texts.Of("common.cancel"), Back))
        );
    }

    public override void Live(in PadState reading) {
        _reader.Read(reading);
        foreach (var control in _reader.Pressed) {
            if (_recorded.Count == 0 && control != starter) {
                Show(Texts.Of("combo.start_with", Starter));
                continue;
            }

            if (_recorded.Count == PadCombo.Longest) Show(Texts.Of("combo.a_combo_can_have_buttons", PadCombo.Longest));
            else if (_recorded.Count == 0 || control != starter) {
                _recorded.Add(control);
                Show(Texts.Of("combo.let_go_of_when_you", Starter));
            }
        }

        foreach (var control in _reader.Released) {
            if (control == starter && _recorded.Count > 0) {
                Finish();
                return;
            }

            if (_recorded.Count == 0 && control == App.Library.Current.Settings.Controls.ControlFor(PadControl.B) &&
                control != starter) {
                Back();
                return;
            }
        }
    }

    private void Finish() {
        var combo = PadCombo.Of(_recorded);
        _recorded.Clear();
        if (combo is null) Show(Texts.Of("combo.keep_holding_while_you_press", Starter));
        else App.Open(new ActionDialog(App, starter, ActionDialog.ComboPrefix + combo.Id, isChoosing: true));
    }

    private void Show(string note) {
        _note.Text = note;
        _shown.Children.Clear();
        _shown.Children.Add(ComboView.Of(_recorded.Count == 0 ? [starter] : _recorded, Type, 40));
        _shown.Opacity = _recorded.Count == 0 ? 0.35 : 1;
    }
}
