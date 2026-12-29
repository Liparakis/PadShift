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
/// <param name="here">The page it is on.</param>
internal sealed class TabsWidget(AppWindow app, string here = Pages.Controller) : Screen(app) {
    /// <summary>On a sheet of the usual size. It is as wide as the window lets it.</summary>
    public static readonly Size Size = new(DeskLayout.Sheet.Width - 2 * 30, 44);

    private Battery? _battery;
    private TextBlock? _controller;

    public override string Title => Texts.Of("tools.tools");
    public override string FirstFocus => "settings";

    public override Control Build() {
        var pages = Row(
            12, PageTab(Pages.Controller, Texts.Of("controller.controller")), PageTab(
                Pages.Menu, Texts.Of("common.quick_menu")
            ),
            PageTab(Pages.Settings, Texts.Of("common.settings"))
        );
        var side = Row(4);
        side.HorizontalAlignment = HorizontalAlignment.Right;
        if (App.Library.CanUndo) side.Children.Add(Small("undo", Texts.Of("common.undo"), App.Undo));
        if (here == Pages.Controller && StudioDialog.CanResume(App))
            side.Children.Add(Small("draw", Texts.Of("design.keep_drawing"), () => StudioDialog.Resume(App)));
        side.Children.Add(Small("type", ControllerText(), () => App.Open(new ControllersDialog(App))));
        _controller = (TextBlock) ((ActionButton) side.Children[^1]).Content!;
        _battery = App.Monitor.Battery;
        var profile = App.Library.Current.Name;
        side.Children.Add(
            Word(
                "profiles", Row(8, Text(profile, 16), new IconView(Icons.Open, 13, 2.4)), 1,
                () => App.Open(new ProfileMenu(App)), $"{Texts.Of("profiles.profiles")}: {profile}"
            )
        );
        return new EndsRow(pages, side);
    }

    public override bool Handle(AppCommand command, string focus) {
        return Pages.Handle(App, command, here);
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

    private ActionButton Word(string id, Control content, double rest, Action press, string label) {
        return new ActionButton(id, ButtonLook.Quiet, Theme, content, press, label) {
            LightsUp = true, RestOpacity = rest
        };
    }

    private Control PageTab(string page, string name) {
        if (page != here) return Word(page, Text(name, 20), 0.6, () => Pages.Open(App, page), name);
        var heading = Heading(name, 20);
        (heading.Margin, heading.VerticalAlignment) = (new Thickness(10, 0), VerticalAlignment.Center);
        return heading;
    }

    private ActionButton Small(string id, string name, Action press) {
        return Word(id, Text(name, 16), Theme.Quiet, press, name);
    }
}
