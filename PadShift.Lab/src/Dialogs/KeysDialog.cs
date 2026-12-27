using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using PadShift.Lab.Actions;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Records a key combination from the keyboard.</summary>
/// <param name="use">Gets the combination.</param>
internal sealed class KeysDialog(AppWindow app, ActionSlot slot, Action<string> use) : Screen(app) {
    private readonly TextBlock _shown = Text(Texts.Of("keys.waiting_for_your_keyboard"), 26);
    private string? _keys;

    public override string Title => Texts.Of("keys.press_the_shortcut_on_your");
    public override string FirstFocus => "use";

    public override void Back() {
        App.Open(new NewActionDialog(App, slot));
    }

    public override Control Build() {
        (_shown.Parent as Panel)?.Children.Remove(_shown);
        AutomationProperties.SetLiveSetting(_shown, AutomationLiveSetting.Polite);
        return Column(
            22, BindingBoard.Header(slot, Title), _shown,
            Row(0, Button("use", ButtonLook.Action, Texts.Of("keys.use_this_shortcut"), Use))
        );
    }

    // Once something is recorded, Enter alone uses it and Escape alone leaves, so the keyboard is enough.
    public override bool KeyPressed(Key key, KeyModifiers modifiers) {
        if (_keys is not null && modifiers == KeyModifiers.None && key is Key.Enter or Key.Escape) {
            if (key == Key.Enter) Use();
            else Back();
            return true;
        }

        if (KeyText.Of(key, modifiers) is not { } pressed) return true;
        _keys = pressed;
        _shown.Text = KeyText.Show(pressed);
        return true;
    }

    private void Use() {
        if (_keys is not null) use(_keys);
        else App.Toast(Texts.Of("keys.press_a_key_or_shortcut"));
    }
}
