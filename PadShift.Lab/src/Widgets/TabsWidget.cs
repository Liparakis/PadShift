using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Dialogs;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Widgets;

/// <summary>The line at the top: the pages on the left, the controller and its profile on the right.</summary>
internal sealed class TabsWidget(AppWindow app) : Screen(app) {
    public static readonly Size Size = new(DeskLayout.Sheet.Width - 2 * 30, 44);
    private Battery? _battery;
    private TextBlock? _controller;

    public override string Title => Texts.Of("tools.tools");
    public override string FirstFocus => "settings";

    public override Control Build() {
        var here = Heading(Texts.Of("controller.controller"), 20);
        here.Margin = new Thickness(10, 0);
        here.VerticalAlignment = VerticalAlignment.Center;
        var pages = Row(
            12, here, Tab("menu", Texts.Of("common.quick_menu"), () => App.Open(new QuickMenuDialog(App))),
            Tab("settings", Texts.Of("common.settings"), () => App.Open(new SettingsDialog(App)))
        );
        var side = Row(4);
        side.HorizontalAlignment = HorizontalAlignment.Right;
        if (App.Library.CanUndo) side.Children.Add(Small("undo", Texts.Of("common.undo"), App.Undo));
        side.Children.Add(Small("type", ControllerText(), () => App.Open(new ControllersDialog(App))));
        _controller = (TextBlock) ((ActionButton) side.Children[^1]).Content!;
        _battery = App.Monitor.Battery;
        var profile = App.Library.Current.Name;
        side.Children.Add(
            Button(
                "profiles", ButtonLook.Quiet, Row(8, Text(profile, 16), new IconView(Icons.Open, 13, 2.4)),
                () => App.Open(new ProfilesWidget(App, 340)), $"{Texts.Of("profiles.profiles")}: {profile}"
            )
        );
        return new Grid { Children = { pages, side } };
    }

    public override void Live(in PadState reading) {
        if (_controller is null || _battery == App.Monitor.Battery) return;
        (_battery, _controller.Text) = (App.Monitor.Battery, ControllerText());
    }

    // Only what is not as usual is said beside the name.
    private string ControllerText() {
        var type = App.Library.Shown;
        return type != App.Library.Connected ? $"{type.Name} · {Texts.Of("controller.not_connected")}"
            : App.Session.View.State != SessionState.Running
                ? $"{type.Name} · {HomeScreen.StatusOf(App.Session.View.State)}"
                : App.Monitor.Battery is { } battery ? $"{type.Name} · {battery.Percent} %" : type.Name;
    }

    private ActionButton Tab(string id, string name, Action open) {
        return Button(id, ButtonLook.Quiet, Text(name, 20, 0.6), open, name);
    }

    private ActionButton Small(string id, string name, Action press) {
        return Button(id, ButtonLook.Quiet, Text(name, 16, Theme.Quiet), press, name);
    }
}
