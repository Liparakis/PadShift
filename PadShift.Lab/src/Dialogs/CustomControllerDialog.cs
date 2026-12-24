using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using PadShift.Core.Input;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Names a controller that the user set up, and chooses which drawing stands for it.</summary>
internal sealed class CustomControllerDialog(AppWindow app) : Shell.Screen(app)
{
    private const string LookPrefix = "look:";

    // Read again on every build, since each choice replaces it.
    private ControllerType Controller => App.Library.Shown;

    public override string Title => Controller.Name;
    public override string FirstFocus => "name";

    /// <summary>Sets up the connected controller, or finds its extra buttons again.</summary>
    public static void Open(AppWindow app)
    {
        if (app.Monitor.Device is { } device && (!app.Library.Shown.IsCustom || app.Library.Shown.Device == device.Key))
        {
            var known = app.Library.Controllers.Of(device);
            var controller = known.IsCustom
                ? ControllerType.Custom(device.Key, known.Name, known.Look, known.Extras.Concat(device.Extras))
                : ControllerType.Custom(device.Key, app.Library.Controllers.SuggestName(device.Name), device.Kind, device.Extras);
            app.Library.SetUp(controller);
            app.Library.Connect(controller);
        }

        app.Open(new CustomControllerDialog(app));
    }

    public override Control Build()
    {
        var looks = new UniformGrid { Columns = 4, ColumnSpacing = 6, RowSpacing = 6 };
        foreach (var look in ControllerType.All)
        {
            looks.Children.Add(Choice(LookPrefix + look.Id, new PadView(look, Theme, 78), look == Controller.Look, () =>
            {
                App.Library.SetUp(ControllerType.Custom(Controller.Device, Controller.Name, look, Controller.Extras));
                App.Draw(LookPrefix + look.Id);
            }, look.Name));
        }

        var extras = Controller.Extras.Count == 0
            ? "No extra buttons found. Paddles that copy another button do whatever that button does."
            : $"{Controller.Extras.Count} found. Choose what they do under the controller drawing.";
        return Column(16,
            Heading(Title, 28),
            Row(12, Button("name", ButtonLook.Action, "Rename", Rename), Button("done", ButtonLook.Action, "Done", () => App.CloseDialog("type")), Button("forget", ButtonLook.Action, "Remove", Forget, "Remove this controller")),
            Column(8, Text("Looks like", 15, Theme.Quiet), looks),
            Column(4, Text("Extra buttons", 15, Theme.Quiet), Text(extras, 17)));
    }

    private void Rename()
    {
        var controller = Controller;
        App.Open(new NameDialog(App, "Name this controller", controller.Name, n => App.Library.Controllers.NameProblem(n, controller), name =>
        {
            App.Library.SetUp(ControllerType.Custom(controller.Device, name, controller.Look, controller.Extras));
            return "type";
        }));
    }

    private void Forget()
    {
        var name = Controller.Name;
        App.Library.Forget(Controller);
        App.CloseDialog("type");
        App.Toast($"Removed {name}. Its profiles come back if you set it up again");
    }
}
