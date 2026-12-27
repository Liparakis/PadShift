using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using PadShift.Core.Input;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Names a controller that the user set up, and chooses which drawing stands for it.</summary>
internal sealed class CustomControllerDialog(AppWindow app) : Shell.Screen(app) {
    private const string LookPrefix = "look:";

    // Read again on every build, since each choice replaces it.
    private ControllerType Controller => App.Library.Shown;

    public override string Title => Controller.Name;
    public override string FirstFocus => "name";

    /// <summary>Sets up the connected controller, or changes one that is set up.</summary>
    public static void Open(AppWindow app) {
        if (app.Monitor.Device is { } device &&
            (!app.Library.Shown.IsCustom || app.Library.Shown.Device == device.Key)) {
            var known = app.Library.Controllers.Of(device);
            var controller = known.IsCustom
                ? ControllerType.Custom(device.Key, known.Name, known.Look, known.Extras)
                : ControllerType.Custom(device.Key, app.Library.Controllers.SuggestName(device.Name), device.Kind, []);
            app.Library.SetUp(controller);
            app.Library.Connect(controller);
        }

        app.Open(new CustomControllerDialog(app));
    }

    public override Control Build() {
        var looks = new UniformGrid { Columns = 4, ColumnSpacing = 6, RowSpacing = 6 };
        foreach (var look in ControllerType.All) {
            looks.Children.Add(
                Choice(
                    LookPrefix + look.Id, new PadView(look, Theme, 78), look == Controller.Look, () => {
                        App.Library.SetUp(
                            ControllerType.Custom(Controller.Device, Controller.Name, look, Controller.Extras)
                        );
                        App.Draw(LookPrefix + look.Id);
                    }, look.Name
                )
            );
        }

        var extras = Controller.Extras.Count == 0
            ? Texts.Of("custom_controller.none_yet_add_them_under")
            : Texts.Of("custom_controller.added_change_them_under_the", Controller.Extras.Count);
        return Column(
            16,
            Heading(Title, 28),
            Row(
                12, Button("name", ButtonLook.Action, Texts.Of("common.rename"), Rename),
                Button("done", ButtonLook.Action, Texts.Of("common.done"), () => App.CloseDialog("type")),
                Button(
                    "forget", ButtonLook.Action, Texts.Of("custom_controller.remove"), Forget,
                    Texts.Of("custom_controller.remove_this_controller")
                )
            ),
            Column(8, Text(Texts.Of("custom_controller.looks_like"), 15, Theme.Quiet), looks),
            Column(4, Text(Texts.Of("custom_controller.extra_buttons"), 15, Theme.Quiet), Text(extras, 17))
        );
    }

    private void Rename() {
        var controller = Controller;
        App.Open(
            new NameDialog(
                App, Texts.Of("custom_controller.name_this_controller"), controller.Name,
                n => App.Library.Controllers.NameProblem(n, controller), name => {
                    App.Library.SetUp(
                        ControllerType.Custom(controller.Device, name, controller.Look, controller.Extras)
                    );
                    return "type";
                }
            )
        );
    }

    private void Forget() {
        var name = Controller.Name;
        App.Library.Forget(Controller);
        App.CloseDialog("type");
        App.Toast(Texts.Of("custom_controller.removed_its_profiles_come_back", name));
    }
}
