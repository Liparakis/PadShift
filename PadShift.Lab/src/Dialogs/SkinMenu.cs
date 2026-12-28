using Avalonia.Controls;
using PadShift.Lab.Actions;
using PadShift.Lab.Shell;
using PadShift.Lab.Storage;

namespace PadShift.Lab.Dialogs;

/// <summary>Chooses the skin, and makes, changes, renames, and deletes the user's own.</summary>
internal sealed class SkinMenu(AppWindow app) : Screen(app) {
    private const string Prefix = "skin:";
    private bool _mayDelete;

    public override string Title => Texts.Of("settings.look");
    public override string FirstFocus => Prefix + Used.Id;
    public override bool IsDropDown => true;
    public override double Width => 300;
    private SkinShelf Shelf => App.Skins;
    private SkinDefinition Used => Theme.Definition;

    public override void Back() {
        App.CloseDialog(SettingsList.LookId);
    }

    public override Control Build() {
        var list = Scroll(Column(2, [.. Shelf.All.Select(BuildSkin)]), 300);
        var steps = Column(2, MenuStep("new", Icons.Add, Texts.Of("skin.new"), Create));
        if (Used.IsOwn) {
            steps.Children.Add(
                MenuStep("edit", Icons.Tune, Texts.Of("skin.change"), () => App.Open(new SkinDialog(App)))
            );
            steps.Children.Add(MenuStep("rename", Icons.Rename, Texts.Of("common.rename"), Rename));
            steps.Children.Add(MenuStep("delete", Icons.Delete, Texts.Of("page_menu.delete"), Delete));
        }

        return Column(8, list, Divider(), steps);
    }

    private ActionButton BuildSkin(SkinDefinition skin) {
        return Choice(Prefix + skin.Id, skin.Name, skin.Id == Used.Id, () => Use(skin), skin.Name);
    }

    private void Use(SkinDefinition skin) {
        App.UseTheme(Theme.Of(skin));
        Back();
    }

    // It starts as a copy of the one in use, and its name can wait.
    private void Create() {
        if (!Shelf.HasRoom) {
            App.Toast(Texts.Of("skin.there_is_no_room"));
            return;
        }

        var name = Texts.Of("skin.my_skin");
        for (var i = 2; Shelf.All.Any(s => s.Name == name); i++) name = $"{Texts.Of("skin.my_skin")} {i}";
        Try(
            () => {
                App.UseTheme(Theme.Of(Shelf.Copy(Used, name)));
                App.Open(new SkinDialog(App));
            }
        );
    }

    private void Rename() {
        App.Open(
            new NameDialog(
                App, Texts.Of("skin.rename"), Used.Name, UserActions.NameProblem, name => {
                    App.UseTheme(Theme.Of(Used with { Name = name }));
                    return SettingsList.LookId;
                }, () => Pages.OpenSettings(App)
            )
        );
    }

    private void Delete() {
        if (!_mayDelete) {
            _mayDelete = true;
            App.Toast(Texts.Of("skin.press_again"));
            return;
        }

        var skin = Used;
        Try(
            () => {
                Shelf.Remove(skin);
                Use(Shelf.All[skin.IsDark ? 0 : 1]);
            }
        );
    }

    private void Try(Action action) {
        try {
            action();
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            App.Toast(e.Message);
        }
    }
}
