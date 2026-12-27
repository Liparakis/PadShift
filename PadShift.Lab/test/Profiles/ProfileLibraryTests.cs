using PadShift.Core.Diagnostics;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Lab.Profiles;
using PadShift.Lab.Storage;

namespace PadShift.Lab.Tests.Profiles;

public sealed class ProfileLibraryTests : IDisposable {
    private readonly List<string> _problems = [];
    private readonly string _root = Directory.CreateTempSubdirectory("padshift-test-").FullName;

    // The session is never updated here, so it needs neither a desktop nor discovery.
    private readonly LabSession _session = new(null!, null!, new LabTimings());

    public void Dispose() {
        Directory.Delete(_root, true);
    }

    private string FolderOf(string slug) {
        return Path.Combine(_root, "configurations", slug);
    }

    private ProfileLibrary Open(ControllerType? type = null) {
        return new ProfileLibrary(
            new LabFolder(_root), _session, type ?? ControllerType.DualSense, _problems
        );
    }

    private static LabConfiguration Speed(LabConfiguration profile, double speed) {
        return profile with { Settings = profile.Settings with { PointerSpeed = speed } };
    }

    [Fact]
    public void AnAppUsesItsOwnProfileAndEverythingElseTheGeneralOne() {
        var library = Open();
        library.Change("Speed", p => Speed(p, 1000));
        library.Create("Browsing", library.Current);
        library.Change("Speed", p => Speed(p, 2000));
        library.ToggleApp("chrome");
        library.Follow("chrome");
        Assert.Equal(2000, _session.Settings.PointerSpeed);
        library.Follow("discord");
        Assert.Equal(1000, _session.Settings.PointerSpeed);

        // In PadShift's own window the shown profile can be felt.
        library.Follow(null);
        Assert.Equal(2000, _session.Settings.PointerSpeed);
        library.Flush();
        var reopened = Open();
        reopened.Follow("chrome");
        Assert.Equal(("Browsing", 2000), (reopened.Active.Name, _session.Settings.PointerSpeed));
        reopened.Follow("discord");
        Assert.Equal("Default", reopened.Active.Name);
        Assert.Empty(_problems);
    }

    [Fact]
    public void AKindOfAppsSharesAProfileUnlessAnAppHasItsOwn() {
        var library = Open();
        library.Create("Web", library.Current);
        library.ToggleApp("category:browsers");
        library.Create("Chrome only", library.Current);
        library.ToggleApp("chrome");
        library.Flush();
        library = Open();
        foreach (var (app, profile) in new[] {
                     ("firefox", "Web"), ("chrome", "Chrome only"), ("discord", "Default"), ("category", "Default")
                 }) {
            library.Follow(app);
            Assert.Equal(profile, library.Active.Name);
        }

        Assert.Empty(_problems);
        Assert.Equal(
            AppCategories.All.Sum(c => c.Apps.Count), AppCategories.All.SelectMany(c => c.Apps).Distinct().Count()
        );
    }

    [Fact]
    public void AFollowerTakesChangesToDefaultExceptWhereItHasItsOwn() {
        var library = Open();
        library.Create("Browsing", library.Current with { Follows = true });
        library.Create("Alone", library.Current with { Follows = false });
        library.Select("Browsing");
        library.Change("Speed", p => Speed(p, 2000));
        library.Select("Default");
        library.Change(
            "Two",
            p => Speed(p, 1000) with {
                Abilities = Abilities.Magnet,
                Settings = Speed(p, 1000).Settings with {
                    MagnetRadius = 90, Controls = p.Settings.Controls.WithAction(PadControl.Y, "padshift:copy")
                }
            }
        );

        LabConfiguration Named(ProfileLibrary from, string name) {
            return from.Profiles.Single(p => p.Name == name);
        }

        var browsing = Named(library, "Browsing");
        Assert.Equal(
            (2000, 90, Abilities.Magnet),
            (browsing.Settings.PointerSpeed, browsing.Settings.MagnetRadius, browsing.Abilities)
        );
        Assert.Equal("padshift:copy", browsing.Settings.Controls.ActionOf(PadControl.Y));
        Assert.Equal(StarterProfile.Settings, Named(library, "Alone").Settings);

        library.Flush();
        Assert.True(Named(Open(), "Browsing").Follows);
        library.Undo();
        Assert.Equal(
            (2000, LabSettings.Default.MagnetRadius),
            (Named(library, "Browsing").Settings.PointerSpeed, Named(library, "Browsing").Settings.MagnetRadius)
        );
        Assert.False(
            ConfigurationFormat.Read(
                ShareCode.Read(ShareCode.Write(browsing)) is var shared ? ConfigurationFormat.Write(shared) : ""
            ).Follows
        );
    }

    [Fact]
    public void AnAbilityChangedInAnAppBelongsToThatAppsProfile() {
        var library = Open();
        library.Create("Browsing", library.Current);
        library.ToggleApp("chrome");
        library.Follow("chrome");
        _session.Abilities = Abilities.Magnet;
        library.Follow("discord");
        Assert.Equal(StarterProfile.Abilities, _session.Abilities);
        library.Follow("chrome");
        Assert.Equal(Abilities.Magnet, _session.Abilities);
    }

    [Fact]
    public void RenamingDeletingAndUndoKeepTheAppsRight() {
        var library = Open();
        library.Create("Browsing", library.Current);
        library.ToggleApp("chrome");
        library.Rename("Browsing", "Web");
        Assert.Equal("Web", library.ProfileOf("chrome"));
        library.Delete("Web");
        Assert.Null(library.ProfileOf("chrome"));
        library.Undo();
        Assert.Equal(["chrome"], library.AppsOf("Web"));
        library.ToggleApp("chrome");
        library.Follow("discord");
        Assert.Equal("Web", library.Active.Name);
    }

    [Fact]
    public void SwitchingWithTheControllerSkipsProfilesThatBelongToApps() {
        var library = Open();
        library.Create("Browsing", library.Current);
        library.ToggleApp("chrome");
        library.Create("Couch", library.Current);
        library.Follow("discord");
        library.Step(1);
        Assert.Equal("Default", library.Active.Name);
        library.Step(1);
        Assert.Equal("Couch", library.Active.Name);
        library.Follow("chrome");
        library.Step(1);
        Assert.Equal("Browsing", library.Active.Name);
    }

    [Fact]
    public void TheDefaultProfileNeverBelongsToAnApp() {
        var library = Open();
        library.ToggleApp("chrome");
        Assert.Null(library.ProfileOf("chrome"));
    }

    [Fact]
    public void AnAppsFileThatCannotBeReadIsKept() {
        var path = Path.Combine(_root, "apps.json");
        File.WriteAllText(path, """{"version":9}""");
        var library = Open();
        library.Create("Browsing", library.Current);
        library.ToggleApp("chrome");
        library.Flush();
        Assert.Equal("""{"version":9}""", File.ReadAllText(path));
        Assert.Single(_problems);
    }

    [Fact]
    public void ChangesReachTheSessionAtOnceAndTheDiskOnFlush() {
        var library = Open();
        library.Create("Couch", library.Current);
        library.Change("Speed", p => Speed(p, 2000));
        Assert.Equal(2000, _session.Settings.PointerSpeed);
        Assert.False(Directory.Exists(FolderOf("dualsense")));

        library.Flush();
        var reopened = Open();
        Assert.Equal(("Couch", 2000), (reopened.Current.Name, reopened.Current.Settings.PointerSpeed));
        Assert.Equal(["Default", "Couch"], reopened.Profiles.Select(p => p.Name));
        Assert.Empty(_problems);
    }

    [Fact]
    public void DefaultCanBeChangedButNeverDeleted() {
        var library = Open();
        library.Flush();
        Assert.False(File.Exists(Path.Combine(FolderOf("dualsense"), "Default.json")));
        library.Change("Speed", p => Speed(p, 900));
        library.Delete(ProfileLibrary.DefaultName);
        library.Flush();
        Assert.Equal(900, Open().Current.Settings.PointerSpeed);
    }

    [Theory]
    [InlineData("Sofa")]
    [InlineData("COUCH")]
    public void RenamingKeepsExactlyOneFile(string name) {
        var library = Open();
        library.Create("Couch", library.Current);
        library.Flush();
        library.Rename("Couch", name);
        library.Flush();
        Assert.Equal(["Default", name], Open().Profiles.Select(p => p.Name));
        Assert.Equal(name, Open().Current.Name);
        Assert.Empty(_problems);
    }

    [Fact]
    public void ADeletedProfileComesBackWithUndoEvenAfterItWasWritten() {
        var library = Open();
        library.Create("Couch", Speed(library.Current, 700));
        library.Flush();
        library.Delete("Couch");
        library.Flush();
        Assert.Equal("Default", Open().Current.Name);
        Assert.Equal("Profile deleted", library.Undo());
        library.Flush();
        Assert.Equal(700, Open().Current.Settings.PointerSpeed);
    }

    [Fact]
    public void EditingAnotherControllerLeavesTheConnectedOneAlone() {
        var library = Open();
        library.Show(ControllerType.Xbox);
        library.Change("Speed", p => Speed(p, 800));
        Assert.Equal(LabSettings.Default.PointerSpeed, _session.Settings.PointerSpeed);
        library.Connect(ControllerType.Xbox);
        Assert.Equal(800, _session.Settings.PointerSpeed);
    }

    [Fact]
    public void AModelChosenWithTheControllerIsKeptAndCanBeUndone() {
        var library = Open();
        _session.Abilities = Abilities.Magnet;
        library.Change("Speed", p => Speed(p, 800));
        Assert.Equal(Abilities.Magnet, library.Current.Abilities);
        library.Undo();
        library.Undo();
        Assert.Equal(StarterProfile.Abilities, _session.Abilities);
    }

    [Fact]
    public void AFileThatCannotBeReadIsNeverOverwritten() {
        Directory.CreateDirectory(FolderOf("dualsense"));
        File.WriteAllText(Path.Combine(FolderOf("dualsense"), "Default.json"), "broken");
        var library = Open();
        Assert.Single(_problems);
        library.Change("Speed", p => Speed(p, 800));
        library.Flush();
        Assert.Equal(
            "broken", File.ReadAllText(Assert.Single(Directory.GetFiles(FolderOf("dualsense"), "*.unreadable")))
        );
        Assert.Equal(800, Open().Current.Settings.PointerSpeed);
    }

    [Theory]
    [InlineData("")]
    [InlineData("default")]
    [InlineData("a/b")]
    [InlineData("..")]
    [InlineData("nul")]
    [InlineData("com1.x")]
    [InlineData("ends.")]
    [InlineData("a name that is far too long")]
    public void NamesThatCannotBeFilesOrAreTakenAreRefused(string name) {
        Assert.NotNull(Open().NameProblem(name));
    }

    [Fact]
    public void AFailedWriteIsReportedOnceAndTriedAgain() {
        var library = Open();
        File.WriteAllText(FolderOf("dualsense"), "a file where the folder should be");
        library.Change("Speed", p => Speed(p, 800));
        library.Flush();
        library.Flush();
        Assert.Single(_problems);
        File.Delete(FolderOf("dualsense"));
        library.Flush();
        Assert.Equal(800, Open().Current.Settings.PointerSpeed);
    }

    [Fact]
    public void AnImportedProfileIsAddedOnceAndUndoRemovesIt() {
        var library = Open();
        var incoming = Speed(library.Current with { Name = "Couch" }, 2000);
        Assert.Equal(("Couch", true), library.Import(incoming));
        Assert.Equal(("Couch", false), library.Import(incoming));
        Assert.Equal(("Couch 2", true), library.Import(Speed(incoming, 2100)));
        library.Undo();
        Assert.Equal(["Default", "Couch"], library.Profiles.Select(p => p.Name));
        library.Flush();
        Assert.Equal(2000, Open().Current.Settings.PointerSpeed);
    }

    [Theory]
    [InlineData("..\\..\\evil", "evil")]
    [InlineData("C:/Windows/x", "CWindowsx")]
    [InlineData("NUL", "Profile 1")]
    [InlineData("", "Profile 1")]
    [InlineData("default", "default 2")]
    [InlineData("A name that is much too long", "A name that is muc")]
    public void AnImportedNameCannotLeaveTheFolder(string name, string used) {
        var library = Open();
        Assert.Equal(used, library.Import(Speed(library.Current with { Name = name }, 2000)).Name);
        library.Flush();
        Assert.Equal([$"{used}.json"], Directory.GetFiles(FolderOf("dualsense")).Select(Path.GetFileName));
    }
}
