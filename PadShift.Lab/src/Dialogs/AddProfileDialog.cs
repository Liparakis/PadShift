using Avalonia.Controls;
using PadShift.Lab.Profiles;
using PadShift.Lab.Shell;
using PadShift.Platform.Windows.Desktop;

namespace PadShift.Lab.Dialogs;

/// <summary>Adds a profile: for one of the open apps, from a friend, or a plain copy.</summary>
internal sealed class AddProfileDialog(AppWindow app) : Shell.Screen(app)
{
    private const string Prefix = "for:";
    private readonly IReadOnlyList<string> _apps = AppWindows.Open();

    public override string Title => "Different buttons for which app?";
    public override string FirstFocus => _apps.Count > 0 ? Prefix + _apps[0] : "friend";

    public override Control Build() => Column(18,
        Heading(Title, 28),
        new ScrollViewer { MaxHeight = 330, Content = _apps.Count > 0 ? Column(2, [.. _apps.Select(BuildApp)]) : Text("Open the app first, then come back.", 18, Theme.Quiet) },
        Row(12, Button("friend", ButtonLook.Action, "Get buttons from a friend", () => App.Open(new ShareDialog(App, isGetting: true))), Button("copy", ButtonLook.Action, "No app, just a copy", Copy)));

    private ActionButton BuildApp(string app)
    {
        var name = AppNames.Of(app);
        return Button(Prefix + app, ButtonLook.Item, Text(name, 18), () => Close(App.Library.CreateFor(app, name)), name);
    }

    private void Copy()
    {
        var name = App.Library.SuggestName();
        App.Library.Create(name, App.Library.Current with { Follows = true });
        Close(name);
    }

    private void Close(string name)
    {
        App.CloseDialog("profile:" + name);
        App.Toast($"{name} is ready. Press a button on the controller to change it");
    }
}
