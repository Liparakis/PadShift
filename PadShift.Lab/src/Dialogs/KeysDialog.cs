using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using PadShift.Lab.Actions;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Records a key combination from the keyboard, or takes a media key from a button.</summary>
/// <param name="use">Gets the combination.</param>
internal sealed class KeysDialog(AppWindow app, Action<string> use) : Shell.Screen(app)
{
    private static readonly string[] Common = ["play_pause", "next_track", "volume_down", "volume_up", "mute", "print_screen"];
    private readonly TextBlock _shown = Text("Press the keys", 26);
    private string? _keys;

    public override string Title => "Which keys?";
    public override string FirstFocus => "keys:" + Common[0];

    public override Control Build()
    {
        (_shown.Parent as Panel)?.Children.Remove(_shown);
        AutomationProperties.SetLiveSetting(_shown, AutomationLiveSetting.Polite);
        var common = new WrapPanel { ItemSpacing = 8, LineSpacing = 8 };
        foreach (var key in Common) common.Children.Add(Button("keys:" + key, ButtonLook.Action, KeyText.Show(key), () => use(key)));
        return Column(18, Heading(Title, 28), _shown, common, Button("use", ButtonLook.Action, "Use these keys", Use));
    }

    // Once something is recorded, Enter alone uses it and Escape alone leaves, so the keyboard is enough.
    public override bool KeyPressed(Key key, KeyModifiers modifiers)
    {
        if (_keys is not null && modifiers == KeyModifiers.None && key is (Key.Enter or Key.Escape))
        {
            if (key == Key.Enter) Use();
            else App.CloseDialog();
            return true;
        }

        if (KeyText.Of(key, modifiers) is not { } pressed) return true;
        _keys = pressed;
        _shown.Text = KeyText.Show(pressed);
        App.Focus("use");
        return true;
    }

    private void Use()
    {
        if (_keys is not null) use(_keys);
    }
}
