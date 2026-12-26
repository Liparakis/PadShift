using Avalonia.Controls;
using Avalonia.Layout;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Chooses which controller type's controls and profiles are shown, connected or not.</summary>
internal sealed class ControllersDialog(AppWindow app) : Shell.Screen(app)
{
    private const string Prefix = "type:";

    public override string Title => "Controllers";
    public override string FirstFocus => Prefix + App.Library.Shown.Id;

    public override Control Build() => Column(14, [Heading(Title, 28), Column(8, [.. SetUp()]), new ScrollViewer
    {
        MaxHeight = 360,
        Content = Column(6, [.. App.Library.Controllers.All.Concat(ControllerType.All).Select(BuildType)]),
    }]);

    // For a controller with paddles, or any that should have a name and profiles of its own.
    private IEnumerable<Control> SetUp()
    {
        if (App.Library.Shown.IsCustom) yield return Edit($"Change {App.Library.Shown.Name}");
        else if (App.Monitor.Device is { } device) yield return Edit($"Set up {device.Name} as your own");
        if (App.Monitor.Device is null || App.Library.Shown != App.Library.Connected) yield break;
        var add = Button("add", ButtonLook.Action, "Add an extra button", () => App.Open(new AddExtraDialog(App)));
        add.HorizontalAlignment = HorizontalAlignment.Left;
        yield return add;
    }

    private ActionButton Edit(string label)
    {
        var button = Button("custom", ButtonLook.Action, label, () => CustomControllerDialog.Open(App));
        button.HorizontalAlignment = HorizontalAlignment.Left;
        return button;
    }

    private ActionButton BuildType(ControllerType type)
    {
        var count = App.Library.CountOf(type);
        var isConnected = type == App.Library.Connected && App.Session.View.State != SessionState.NoController;
        var text = Column(2,
            Text(type.Name, 19),
            Text($"{(isConnected ? "Connected, " : "")}{count} {(count == 1 ? "profile" : "profiles")}", 14, Theme.Quiet));
        return Choice(Prefix + type.Id, Row(18, new PadView(type, Theme, 74), text), type == App.Library.Shown, () =>
        {
            App.Library.Show(type);
            App.CloseDialog();
        }, type.Name);
    }
}
