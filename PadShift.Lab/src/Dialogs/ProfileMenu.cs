using Avalonia.Controls;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Lab.Overlay;
using PadShift.Lab.Profiles;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>The profiles of the shown controller type, and everything that can be done with the one in use.</summary>
internal sealed class ProfileMenu(AppWindow app) : Screen(app) {
    private readonly ProfileSteps _steps = new(app);

    public override string Title => Texts.Of("profiles.profiles");
    public override string FirstFocus => ProfileSteps.Prefix + App.Library.Current.Name;
    public override bool IsDropDown => true;
    public override double Width => 300;

    public override void Back() {
        App.CloseDialog("profiles");
    }

    public override bool Handle(AppCommand command, string focus) {
        if (command != AppCommand.New) return false;
        _steps.Create();
        return true;
    }

    public override Control Build() {
        var steps = Column(2, MenuStep("new", Icons.Add, Texts.Of("profiles.new_profile"), _steps.Create));
        if (App.Library.Current.Name != ProfileLibrary.DefaultName) {
            steps.Children.Add(MenuStep("rename", Icons.Rename, Texts.Of("common.rename"), _steps.Rename));
            steps.Children.Add(
                MenuStep("apps", Icons.Apps, Texts.Of("profiles.choose_apps"), () => App.Open(new AppsDialog(App)))
            );
        }

        steps.Children.Add(
            MenuStep("share", Icons.Share, Texts.Of("profiles.share_or_add"), () => App.Open(new ShareDialog(App)))
        );
        if (App.Library.Current.Name != ProfileLibrary.DefaultName)
            steps.Children.Add(MenuStep("delete", Icons.Delete, Texts.Of("page_menu.delete"), _steps.Delete));
        return Column(8, Scroll(Column(2, [.. App.Library.Profiles.Select(BuildProfile)]), 300), Divider(), steps);
    }

    private ActionButton BuildProfile(LabConfiguration profile) {
        var apps = string.Join(", ", App.Library.AppsOf(profile.Name).Select(AppNames.Of));
        return Choice(
            ProfileSteps.Prefix + profile.Name, profile.Name, profile == App.Library.Current, () => {
                App.Library.Select(profile.Name);
                Back();
            }, apps.Length > 0 ? Texts.Of("profiles.for", profile.Name, apps) : profile.Name
        );
    }
}
