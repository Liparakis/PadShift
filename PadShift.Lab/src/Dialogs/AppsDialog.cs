using Avalonia.Controls;
using PadShift.Lab.Profiles;
using PadShift.Lab.Shell;
using PadShift.Platform.Windows.Desktop;

namespace PadShift.Lab.Dialogs;

/// <summary>Chooses the apps that switch to the current profile by themselves, and whether it follows Default.</summary>
internal sealed class AppsDialog : Shell.Screen
{
    private const string Prefix = "app:";
    private readonly IReadOnlyList<string> _apps;

    public AppsDialog(AppWindow app) : base(app)
    {
        // Kept in place while the dialog is open, so nothing moves under the user's thumb.
        var chosen = app.Library.AppsOf(app.Library.Current.Name).Where(a => AppCategories.Find(a) is null).ToList();
        _apps = [.. chosen, .. AppWindows.Open().Except(chosen)];
    }

    public override string Title => $"Apps for {App.Library.Current.Name}";
    public override string FirstFocus => Prefix + AppCategories.All[0].Id;

    public override Control Build()
    {
        var name = App.Library.Current.Name;
        var list = Column(6, [.. AppCategories.All.Select(c => BuildApp(c.Id)), new Border { Padding = new Avalonia.Thickness(4, 10, 0, 2), Child = Text(_apps.Count > 0 ? "Or single apps" : "Open an app first to choose it alone", 15, Theme.Quiet) }, .. _apps.Select(BuildApp)]);

        // Room for the scroll bar.
        list.Margin = new Avalonia.Thickness(0, 0, 14, 0);
        return Column(16,
            Heading(Title, 28),
            Text(App.Library.AppsOf(name).Any() ? "PadShift uses this profile in these apps only." : "Choose apps, and PadShift switches to this profile in them.", 16, Theme.Quiet),
            new ScrollViewer { MaxHeight = 280, Content = list },
            Choice("follow", Column(1, Text("Follow Default", 18), Text("Changes to Default come here too, except where this profile has its own", 15, Theme.Quiet)), App.Library.Current.Follows, Follow, "Follow Default"),
            Row(12, Button("changes", ButtonLook.Action, "See what it changes", () => App.Open(new ChangesDialog(App))), Button("done", ButtonLook.Action, "Done", () => App.CloseDialog())));
    }

    private void Follow()
    {
        App.Library.Change("Following Default", p => p with { Follows = !p.Follows });
        App.Draw("follow");
    }

    private ActionButton BuildApp(string app)
    {
        var owner = App.Library.ProfileOf(app);
        var isChosen = owner == App.Library.Current.Name;
        var kind = AppCategories.OfApp(app);
        var byKind = kind is null ? null : App.Library.ProfileOf(kind.Id);
        var note = isChosen ? "" : owner ?? (byKind == App.Library.Current.Name ? kind!.Name : byKind) ?? "";
        return Choice(Prefix + app, Row(12, Text(AppNames.Of(app), 18), Text(note, 15, Theme.Quiet)), isChosen, () => App.Library.ToggleApp(app),
            note.Length > 0 ? $"{AppNames.Of(app)}, uses {note}" : AppNames.Of(app));
    }
}
