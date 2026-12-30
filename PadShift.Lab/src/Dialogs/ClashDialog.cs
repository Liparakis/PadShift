using Avalonia.Controls;
using PadShift.Lab.Shell;
using PadShift.Platform.Windows.Controllers;

namespace PadShift.Lab.Dialogs;

/// <summary>Says what to do when another program uses the controller too. PadShift changes nothing in it.</summary>
internal sealed class ClashDialog(AppWindow app) : Screen(app) {
    private readonly bool _isSteam = SteamClient.IsRunning;

    public override string Title => Texts.Of("clash.title");
    public override string FirstFocus => _isSteam ? "steam" : "done";

    public override Control Build() {
        var buttons = Row(12);
        if (_isSteam) buttons.Children.Add(Button("steam", ButtonLook.Action, Texts.Of("clash.open_steam"), OpenSteam));
        buttons.Children.Add(Button("done", ButtonLook.Action, Texts.Of("common.done"), Back));
        return Column(
            20, Column(3, Heading(Title, 34), Text(Texts.Of("clash.about"), 16, Theme.Quiet)),
            Text(Texts.Of(_isSteam ? "clash.steam_steps" : "clash.other_steps"), 18), buttons
        );
    }

    private void OpenSteam() {
        if (!SteamClient.ShowControllerSettings()) App.Toast(Texts.Of("clash.no_steam"));
    }
}
