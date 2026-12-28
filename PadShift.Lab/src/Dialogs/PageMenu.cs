using Avalonia.Controls;
using PadShift.Lab.Actions;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Sharing;
using PadShift.Lab.Shell;
using PadShift.Lab.Storage;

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
        var steps = Column(2, MenuStep("new", Icons.Add, Texts.Of("page_menu.new"), Create));
        if (App.Layout.IsOwn) {
            steps.Children.Add(MenuStep("rename", Icons.Rename, Texts.Of("common.rename"), Rename));
            steps.Children.Add(MenuStep("delete", Icons.Delete, Texts.Of("page_menu.delete"), Delete));
        }

        steps.Children.Add(MenuStep("share", Icons.Share, Texts.Of("look.share"), Share));
        steps.Children.Add(MenuStep("add", Icons.Download, Texts.Of("look.add_from_a_file"), () => AddLookDialog.Choose(App)));
        return Column(8, list, Divider(), steps);
    }

    private ActionButton BuildPage(Layout layout) {
        return Choice(Prefix + layout.Id, layout.Name(), layout.Id == App.Layout.Id, () => Use(layout), layout.Name());
    }

    private void Use(Layout layout) {
        App.UseLayout(layout);
        // Also when it was in use already, since it can have a new name or take the place of a deleted one.
        App.Desk.Save();
        Pages.OpenSettings(App, SettingsList.PageId);
    }

    // It starts as a copy, ready to be moved around. Its name can wait.
    private void Create() {
        if (!Shelf.HasRoom) {
            App.Toast(Texts.Of("page_menu.there_is_no_room"));
            return;
        }

        var name = Texts.Of("page_menu.my_page");
        for (var i = 2; Shelf.Layouts.Any(l => l.Name() == name); i++) name = $"{Texts.Of("page_menu.my_page")} {i}";
        App.UseLayout(Shelf.Copy(App.Layout, name));
        App.CloseDialog();
        App.Arrange();
        App.Toast(Texts.Of("page_menu.made", name));
    }

    private void Share() {
        try {
            var look = new LookSharer(Shelf, App.Skins, App.Actions).Collect(App.Skin.Definition, out var staying);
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

        Shelf.Remove(App.Layout);
        Use(App.Layout);
    }
}
