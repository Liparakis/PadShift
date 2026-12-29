using Avalonia;
using Avalonia.Controls;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Profiles;
using PadShift.Lab.Shell;
using PadShift.Lab.Storage;
using PadShift.Platform.Windows.Desktop;

namespace PadShift.Lab.Dialogs;

/// <summary>Chooses the apps that a front page belongs to.</summary>
internal sealed class PageAppsDialog : Screen {
    private const string Prefix = "app:";
    private readonly IReadOnlyList<string> _apps;
    private readonly Layout _page;

    public PageAppsDialog(AppWindow app) : base(app) {
        _page = app.Layout;
        // Kept in place while the dialog is open, so nothing moves under the user's thumb.
        var chosen = Shelf.Apps.Where(a => a.Value == _page.Id && AppCategories.Find(a.Key) is null)
                          .Select(a => a.Key).ToList();
        _apps = [.. chosen, .. AppWindows.Open().Except(chosen)];
    }

    public override string Title => Texts.Of("page_apps.apps_for", _page.Name());
    public override string FirstFocus => Prefix + AppCategories.All[0].Id;
    private LayoutShelf Shelf => App.Desk.Shelf;

    public override void Back() {
        Pages.OpenSettings(App, SettingsList.PageId);
    }

    public override Control Build() {
        var list = Column(
            6,
            [
                .. AppCategories.All.Select(c => BuildApp(c.Id)),
                new Border {
                    Padding = new Thickness(4, 10, 0, 2),
                    Child = Text(
                        _apps.Count > 0 ? Texts.Of("apps.or_single_apps") : Texts.Of("apps.open_an_app_first_to"), 15,
                        Theme.Quiet
                    )
                },
                .. _apps.Select(BuildApp)
            ]
        );
        return Column(
            16, Heading(Title, 34), Text(Texts.Of("page_apps.padshift_shows_it_when"), 16, Theme.Quiet),
            Scroll(list, 400)
        );
    }

    private ActionButton BuildApp(string app) {
        var owner = Shelf.Layouts.FirstOrDefault(l => l.Id == Shelf.Apps.GetValueOrDefault(app));
        var isChosen = owner?.Id == _page.Id;
        var note = isChosen ? "" : owner?.Name() ?? "";
        return Choice(
            Prefix + app, Row(12, Text(AppNames.Of(app), 18), Text(note, 15, Theme.Quiet)), isChosen, () => {
                Shelf.Give(app, isChosen ? null : _page);
                App.Desk.Save();
                App.Draw(Prefix + app);
            }, note.Length > 0 ? Texts.Of("apps.uses", AppNames.Of(app), note) : AppNames.Of(app)
        );
    }
}
