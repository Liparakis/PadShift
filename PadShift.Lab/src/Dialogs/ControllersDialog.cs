using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Chooses which controller type's controls and profiles are shown, connected or not.</summary>
internal sealed class ControllersDialog(AppWindow app) : Screen(app) {
    private const string Prefix = "type:";

    public override string Title => Texts.Of("controllers.controllers");
    public override string FirstFocus => Prefix + App.Library.Shown.Id;

    private static string Describe(int count, bool isConnected) {
        var profiles = count == 1 ? Texts.Of("controllers.one_profile") : Texts.Of("controllers.profiles", count);
        return isConnected ? Texts.Of("controllers.connected", profiles) : profiles;
    }

    public override Control Build() {
        return Column(
            14, Heading(Title, 34), Column(8, [.. SetUp()]), new ScrollViewer {
                // All that come with PadShift fit. It still scrolls when the user has added more.
                MaxHeight = 416, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                Content = Column(2, [.. App.Library.Controllers.All.Concat(ControllerType.All).Select(BuildType)])
            }
        );
    }

    // For a controller with paddles, or any that should have a name and profiles of its own.
    private IEnumerable<Control> SetUp() {
        if (App.Library.Shown.IsCustom) yield return Edit(Texts.Of("controllers.change", App.Library.Shown.Name));
        else if (App.Monitor.Device is { } device)
            yield return Edit(Texts.Of("controllers.set_up_as_your_own", device.Name));
        if (App.Monitor.Device is null || App.Library.Shown != App.Library.Connected) yield break;
        var add = Button(
            "add", ButtonLook.Action, Texts.Of("controllers.add_an_extra_button"),
            () => App.Open(new AddExtraDialog(App))
        );
        add.HorizontalAlignment = HorizontalAlignment.Left;
        yield return add;
    }

    private ActionButton Edit(string label) {
        var button = Button("custom", ButtonLook.Action, label, () => CustomControllerDialog.Open(App));
        button.HorizontalAlignment = HorizontalAlignment.Left;
        return button;
    }

    private ActionButton BuildType(ControllerType type) {
        var count = App.Library.CountOf(type);
        var isConnected = type == App.Library.Connected && App.Session.View.State != SessionState.NoController;
        var text = Column(
            2,
            Text(type.Name, 19),
            Text(Describe(count, isConnected), 14, Theme.Quiet)
        );
        return Choice(
            Prefix + type.Id, Row(18, new PadView(type, Theme, 62), text), type == App.Library.Shown, () => {
                App.Library.Show(type);
                App.CloseDialog();
            }, type.Name
        );
    }
}
