using Avalonia.Controls;
using PadShift.Core.Input;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Everything that is not needed every day.</summary>
internal sealed class SettingsDialog(AppWindow app) : Shell.Screen(app)
{
    public override string Title => "Settings";
    public override string FirstFocus => "lessons";

    public override Control Build()
    {
        var light = Theme.Name == Theme.All[1].Name;
        var list = Column(4,
            Item("lessons", "Show me the controls", () => App.Open(new WelcomeDialog(App))),
            Item("tune", "Fit to my hands", () => App.Open(new TuneDialog(App))),
            Item("fine", "Fine-tune the pointer", () => App.Open(new FineTuneDialog(App))),
            Item("friend", "Get buttons from a friend", () => App.Open(new ShareDialog(App, isGetting: true))),
            Switch("light", "Light colors", light, () => App.UseTheme(Theme.All[light ? 0 : 1])),
            Item("arrange", "Move things around", () =>
            {
                App.CloseDialog();
                App.Arrange();
            }));
        if (App.Library.Shown.Extras.Count > 0 || App.Library.Shown == App.Library.Connected && App.Monitor.Device is not null)
        {
            list.Children.Add(Item("extras", "My controller has more buttons", () => App.Open(App.Library.Shown.Extras.Count == 0 ? new AddExtraDialog(App) : new ExtrasDialog(App))));
        }

        list.Children.Add(Item("tools", "Every single value", App.OpenTools));
        var stop = Row(8, Text("Stop from anywhere: hold", 16, Theme.Quiet), Glyph(PadControl.View), Text("+", 16, Theme.Quiet), Glyph(PadControl.Menu), Text("for a second", 16, Theme.Quiet));
        return Column(18, Heading(Title, 28), list, stop);
    }

    private ActionButton Item(string id, string name, Action press) => Button(id, ButtonLook.Item, Text(name, 18), press, name);
}
