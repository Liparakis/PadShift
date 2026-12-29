using Avalonia.Controls;
using PadShift.Lab.Actions;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Sharing;
using PadShift.Lab.Shell;
using PadShift.Lab.Storage;
using PadShift.Lab.Studio;

namespace PadShift.Lab.Dialogs;

/// <summary>Chooses the front page, and makes, renames, and removes the user's own.</summary>
internal sealed class PageMenu(AppWindow app) : Screen(app) {
    private const string Prefix = "page:";
    private bool _mayDelete;

    public override string Title => Texts.Of("settings.front_page");
    public override string FirstFocus => Prefix + App.Layout.Id;
    public override bool IsDropDown => true;
    public override double Width => 300;
    private LayoutShelf Shelf => App.Desk.Shelf;

    public override void Back() {
        App.CloseDialog(SettingsList.PageId);
    }

    public override Control Build() {
        var list = Scroll(Column(2, [.. Shelf.Layouts.Select(BuildPage)]), 300);
        var steps = Column(
            2, MenuStep("new", Icons.Add, Texts.Of("page_menu.new"), Create),
            MenuStep("empty", Icons.Rename, Texts.Of("page_menu.empty"), CreateEmpty)
        );
        if (!App.Layout.IsBlank)
            steps.Children.Add(MenuStep("apart", Icons.Tune, Texts.Of("page_menu.take_apart"), TakeApart));
        if (App.Layout.IsBlank)
            steps.Children.Add(
                MenuStep(
                    "draw",
                    Icons.Tune,
                    Texts.Of("design.draw_this_page"),
                    () => StudioDialog.Open(App, App.Desk.PageDesign)
                )
            );
        steps.Children.Add(
            MenuStep("apps", Icons.Window, Texts.Of("page_apps.for_some_apps"), () => App.Open(new PageAppsDialog(App)))
        );
        if (App.Layout.IsOwn) {
            steps.Children.Add(MenuStep("rename", Icons.Rename, Texts.Of("common.rename"), Rename));
            steps.Children.Add(MenuStep("delete", Icons.Delete, Texts.Of("page_menu.delete"), Delete));
        }

        steps.Children.Add(MenuStep("share", Icons.Share, Texts.Of("look.share"), Share));
        steps.Children.Add(
            MenuStep("add", Icons.Download, Texts.Of("look.add_from_a_file"), () => AddLookDialog.Choose(App))
        );
        return Column(8, list, Divider(), steps);
    }

    private ActionButton BuildPage(Layout layout) {
        return Choice(Prefix + layout.Id, layout.Name(), layout.Id == App.Layout.Id, () => Pick(layout), layout.Name());
    }

    // It comes with its own look, if it has one.
    private void Pick(Layout layout) {
        AppPages.Use(App, layout);
        Use(layout);
    }

    private void Use(Layout layout) {
        App.UseLayout(layout);
        // Also when it was already there for an app that has it.
        Shelf.Use(layout);
        // Also when it was in use already, since it can have a new name or take the place of a deleted one.
        App.Desk.Save();
        Pages.OpenSettings(App, SettingsList.PageId);
    }

    // It starts as a copy, ready to be moved around. Its name can wait.
    private void Create() {
        if (FreeName() is not { } name) return;
        var (from, drawn) = (App.Layout, App.Desk.PageDesign);
        var page = Shelf.Copy(from, name);
        try {
            if (from.IsBlank) App.Studio.Shelf.Copy(drawn, DesignShelf.PageId(page), name);
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            Shelf.Remove(page);
            App.Toast(e.Message);
            return;
        }

        App.UseLayout(page);
        App.CloseDialog(toFront: true);
        App.Arrange();
        App.Toast(Texts.Of("page_menu.made", name));
    }

    // Nothing is on it, so it opens ready to be drawn on.
    private void CreateEmpty() {
        if (FreeName() is not { } name) return;
        App.UseLayout(Shelf.Add(name, Layout.Blank.Id, new Dictionary<string, Place>()));
        StudioDialog.Open(App, App.Desk.PageDesign);
    }

    // A copy, so the page itself stays as it is.
    private void TakeApart() {
        if (FreeName() is not { } name) return;
        var (pieces, places) = PageParts.Of(App.Desk);
        var page = Shelf.Add(name, Layout.Blank.Id, places, Shelf.SkinOf(App.Layout), Shelf.MakerOf(App.Layout));
        try {
            var paper = App.Studio.Shelf.New(name, DeskLayout.Sheet.Width, DeskLayout.Sheet.Height);
            App.Studio.Shelf.Keep(paper with {
                    Id = DesignShelf.PageId(page), IsPage = true, Elements = pieces, Adapts = App.Desk.Adapts,
                    Folder = App.Studio.Shelf.FolderOf(DesignShelf.PageId(page))
                }
            );
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            Shelf.Remove(page);
            App.Toast(e.Message);
            return;
        }

        App.UseLayout(page);
        StudioDialog.Open(App, App.Desk.PageDesign);
        App.Toast(Texts.Of("page_menu.taken_apart", name));
    }

    private string? FreeName() {
        if (!Shelf.HasRoom || !App.Studio.Shelf.HasRoom) {
            App.Toast(Texts.Of("page_menu.there_is_no_room"));
            return null;
        }

        var name = Texts.Of("page_menu.my_page");
        for (var i = 2; Shelf.Layouts.Any(l => l.Name() == name); i++) name = $"{Texts.Of("page_menu.my_page")} {i}";
        return name;
    }

    private void Share() {
        try {
            var look = new LookSharer(Shelf, App.Skins, App.Actions, App.Studio.Shelf).Collect(
                App.Skin.Definition, out var staying
            );
            App.Open(new ShareLookDialog(App, look, staying));
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            App.Toast(e.Message);
        }
    }

    private void Rename() {
        var layout = App.Layout;
        App.Open(
            new NameDialog(
                App, Texts.Of("page_menu.rename"), layout.Name(), UserActions.NameProblem, name => {
                    Shelf.Rename(layout, name);
                    Use(App.Layout);
                    return null;
                }, () => Pages.OpenSettings(App, SettingsList.PageId)
            )
        );
    }

    private void Delete() {
        if (!_mayDelete) {
            _mayDelete = true;
            App.Toast(Texts.Of("page_menu.press_again"));
            return;
        }

        try {
            if (App.Layout.IsBlank) App.Studio.Shelf.Remove(App.Desk.PageDesign);
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            App.Toast(e.Message);
            return;
        }

        var skin = Shelf.SkinOf(App.Layout);
        Shelf.Remove(App.Layout);
        Pick(Shelf.Current);
        if (skin is null || Shelf.Layouts.Any(l => Shelf.SkinOf(l) == skin)) return;
        try {
            if (App.Skins.All.FirstOrDefault(s => s.Id == skin) is { } unused) App.Skins.Remove(unused);
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            App.Toast(e.Message);
        }
    }
}
