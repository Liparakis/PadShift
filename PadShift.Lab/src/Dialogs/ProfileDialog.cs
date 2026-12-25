using Avalonia.Controls;
using PadShift.Lab.Profiles;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Everything that can be done with the current profile.</summary>
internal sealed class ProfileDialog(AppWindow app) : Shell.Screen(app)
{
    private bool IsDefault => App.Library.Current.Name == ProfileLibrary.DefaultName;

    public override string Title => App.Library.Current.Name;
    public override string FirstFocus => IsDefault ? "share" : "apps";
    public override double Width => 460;

    public override Control Build()
    {
        var list = Column(4);
        if (!IsDefault)
        {
            list.Children.Add(Item("apps", "Choose its apps", () => App.Open(new AppsDialog(App))));
            list.Children.Add(Item("rename", "Rename", Rename));
        }

        list.Children.Add(Item("share", "Send to a friend", () => App.Open(new ShareDialog(App, isGetting: false))));
        if (!IsDefault)
        {
            list.Children.Add(Item("changes", "What is different", () => App.Open(new ChangesDialog(App))));
            list.Children.Add(Item("delete", "Delete", Delete));
        }

        return Column(16, Heading(Title, 28), list);
    }

    private ActionButton Item(string id, string name, Action press) => Button(id, ButtonLook.Item, Text(name, 18), press, name);

    private void Rename()
    {
        var name = App.Library.Current.Name;
        App.Open(new NameDialog(App, "Rename profile", name, n => App.Library.NameProblem(n, name), next =>
        {
            App.Library.Rename(name, next);
            return "profile:" + next;
        }));
    }

    // Undo brings it back, so there is no question to answer first.
    private void Delete()
    {
        var name = App.Library.Current.Name;
        App.Library.Delete(name);
        App.CloseDialog("profile:" + App.Library.Current.Name);
        App.Toast($"Deleted {name}. Undo brings it back");
    }
}
