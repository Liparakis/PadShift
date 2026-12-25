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

/// <summary>The profiles of the shown controller type, each with where it is used.</summary>
internal sealed class ProfilesWidget(AppWindow app) : Shell.Screen(app)
{
    private const string Prefix = "profile:";

    public override string Title => "Buttons per app";
    public override string FirstFocus => Prefix + App.Library.Current.Name;

    public override bool Handle(AppCommand command, string focus)
    {
        if (command != AppCommand.New) return false;
        Add();
        return true;
    }

    public override Control Build()
    {
        var list = Column(2, [.. App.Library.Profiles.Select(BuildProfile)]);
        list.Margin = new Thickness(0, 0, 10, 0);
        var tools = Row(8, Pill("edit", "Edit", () => App.Open(new ProfileDialog(App))), Pill("new", "Add app", Add));
        tools.HorizontalAlignment = HorizontalAlignment.Right;
        var title = Heading(Title, 18);
        title.VerticalAlignment = VerticalAlignment.Center;
        return Column(6, new Grid { Children = { title, tools } }, new ScrollViewer { Content = list, Height = 108, Margin = new Thickness(-12, 0, -10, 0) });
    }

    private void Add() => App.Open(new AddProfileDialog(App));

    private ActionButton Pill(string id, string name, Action press)
    {
        var pill = Button(id, ButtonLook.Action, name, press);
        (pill.FontSize, pill.Padding) = (15, new Thickness(12, 6));
        return pill;
    }

    private ActionButton BuildProfile(LabConfiguration profile)
    {
        var apps = string.Join(", ", App.Library.AppsOf(profile.Name).Select(AppNames.Of));
        var where = apps.Length > 0 ? apps : profile.Name == ProfileLibrary.DefaultName ? "Everywhere" : "";
        var note = Text(where == profile.Name ? "" : where, 14, Theme.Quiet);
        (note.TextWrapping, note.TextTrimming, note.MaxWidth) = (TextWrapping.NoWrap, TextTrimming.CharacterEllipsis, 120);
        var row = Choice(Prefix + profile.Name, Row(10, Text(profile.Name, 18), note), profile == App.Library.Current, () => App.Library.Select(profile.Name), where.Length > 0 ? $"{profile.Name}, for {where}" : profile.Name);
        row.Padding = new Thickness(12, 5);
        return row;
    }
}
