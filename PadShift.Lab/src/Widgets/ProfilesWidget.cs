using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Lab.Dialogs;
using PadShift.Lab.Profiles;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Widgets;

/// <summary>The profiles of the shown controller type. A block on the page, or a screen of its own.</summary>
internal sealed class ProfilesWidget(AppWindow app, double listHeight = 108) : Screen(app) {
    private const string Prefix = "profile:";

    public override string Title => Texts.Of("profiles.profiles");
    public override string FirstFocus => Prefix + App.Library.Current.Name;

    public override bool Handle(AppCommand command, string focus) {
        if (command != AppCommand.New) return false;
        Create();
        return true;
    }

    public override Control Build() {
        var library = App.Library;
        var list = Column(2, [.. library.Profiles.Select(BuildProfile)]);
        list.Margin = new Thickness(0, 0, 10, 0);
        var tools = Row(0);
        if (library.Current.Name != ProfileLibrary.DefaultName) {
            tools.Children.Add(
                Tool(
                    "apps", Icons.Apps, () => App.Open(new AppsDialog(App)),
                    Texts.Of("profiles.apps_for_this_profile_and")
                )
            );
            tools.Children.Add(Tool("rename", Icons.Rename, Rename, Texts.Of("profiles.rename_profile")));
            tools.Children.Add(Tool("delete", Icons.Delete, Delete, Texts.Of("profiles.delete_profile")));
        }

        tools.Children.Add(
            Tool(
                "share", Icons.Share, () => App.Open(new ShareDialog(App)), Texts.Of("profiles.share_or_add_a_profile")
            )
        );
        tools.Children.Add(Tool("new", Icons.Add, Create, Texts.Of("profiles.new_profile")));
        // Five tools and the title have to fit beside each other.
        foreach (var tool in tools.Children) tool.Width = 37;
        tools.HorizontalAlignment = HorizontalAlignment.Right;
        tools.Margin = new Thickness(0, 0, -10, 0);
        var title = Heading(Title, 22);
        title.VerticalAlignment = VerticalAlignment.Center;
        return Column(
            4, new Grid { Children = { title, tools } },
            new ScrollViewer { Content = list, Height = listHeight, Margin = new Thickness(-12, 0, -10, 0) }
        );
    }

    private ActionButton BuildProfile(LabConfiguration profile) {
        var apps = string.Join(", ", App.Library.AppsOf(profile.Name).Select(AppNames.Of));
        var note = Text(apps, 14, Theme.Quiet);
        (note.TextWrapping, note.TextTrimming, note.MaxWidth) =
            (TextWrapping.NoWrap, TextTrimming.CharacterEllipsis, 120);
        var row = Choice(
            Prefix + profile.Name, Row(10, Text(profile.Name, 18), note), profile == App.Library.Current,
            () => App.Library.Select(profile.Name),
            apps.Length > 0 ? Texts.Of("profiles.for", profile.Name, apps) : profile.Name, false
        );
        row.Padding = new Thickness(12, 5);
        return row;
    }

    // A new profile is a copy, ready to use. Naming it can wait. It follows Default until the user says otherwise.
    private void Create() {
        var name = App.Library.SuggestName();
        App.Library.Create(name, App.Library.Current with { Follows = true });
        App.Draw(Prefix + name);
    }

    private void Rename() {
        var name = App.Library.Current.Name;
        App.Open(
            new NameDialog(
                App, Texts.Of("profiles.rename_profile"), name, n => App.Library.NameProblem(n, name), next => {
                    App.Library.Rename(name, next);
                    return Prefix + next;
                }
            )
        );
    }

    // Undo brings it back, so there is no question to answer first.
    private void Delete() {
        var name = App.Library.Current.Name;
        App.Library.Delete(name);
        App.Draw(FirstFocus);
        App.Toast(Texts.Of("profiles.deleted_undo_brings_it_back", name));
    }
}
