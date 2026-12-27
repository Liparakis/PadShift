using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Core.Settings;

namespace PadShift.Core.Tests.Settings;

public class QuickMenuFormatTests {
    private static LabConfiguration With(QuickMenuLayout menu, ControlMap? map = null) {
        return new LabConfiguration(
            "x", Abilities.Jumps, LabSettings.Default with { Menu = menu, Controls = map ?? ControlMap.Default }
        );
    }

    [Fact]
    public void AMenuAndUnknownActionsSurviveFilesAndCodes() {
        var profile = With(
            QuickMenuLayout.Default.With(3, null).With(5, "padshift:from_the_future"),
            ControlMap.Default.WithAction(PadControl.Y, "padshift:copy")
        );
        foreach (var read in new[] {
                     ConfigurationFormat.Read(ConfigurationFormat.Write(profile)),
                     ShareCode.Read(ShareCode.Write(profile))
                 }) {
            Assert.Equal(profile.Settings.Menu, read.Settings.Menu);
            Assert.Equal(profile.Settings.Controls, read.Settings.Controls);
        }

        Assert.Contains("\"version\": 6", ConfigurationFormat.Write(profile));
        Assert.DoesNotContain("\"menu\"", ConfigurationFormat.Write(With(QuickMenuLayout.Default)));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("""["padshift:mute"]""")]
    [InlineData("""["calc.exe",null,null,null,null,null,null,null]""")]
    [InlineData("""["padshift:../x",null,null,null,null,null,null,null]""")]
    public void AWrongMenuIsRefused(string menu) {
        Assert.Throws<ConfigurationFormatException>(() =>
            ConfigurationFormat.Read($$"""{"version":6,"model":"hybrid","menu":{{menu}}}""")
        );
    }

    [Fact]
    public void TheSecondWheelSurvivesFilesAndCodesAndOnlyThenNeedsTheNewFormat() {
        var profile = With(QuickMenuLayout.Default) with {
            Settings = LabSettings.Default with {
                SecondMenu = QuickMenuLayout.SecondDefault.With(0, null).With(2, "padshift:mute")
            }
        };
        Assert.Contains("\"version\": 9", ConfigurationFormat.Write(profile));
        foreach (var read in new[] {
                     ConfigurationFormat.Read(ConfigurationFormat.Write(profile)),
                     ShareCode.Read(ShareCode.Write(profile))
                 }) Assert.Equal(profile.Settings, read.Settings);
        Assert.DoesNotContain("secondMenu", ConfigurationFormat.Write(With(QuickMenuLayout.Default)));
        Assert.Throws<ConfigurationFormatException>(() => ConfigurationFormat.Read(
                """{"version":9,"model":"hybrid","secondMenu":["calc.exe",null,null,null,null,null,null,null]}"""
            )
        );
    }

    // A code leaves out a menu that was not changed, so another default would change codes that people already shared.
    [Fact]
    public void TheMenuOfSharedCodesNeverChanges() {
        Assert.Equal(
            "padshift:volume_up padshift:play_pause padshift:next_track padshift:screenshot " +
            "padshift:volume_down padshift:show_desktop padshift:previous_track padshift:mute_microphone",
            string.Join(' ', QuickMenuLayout.Default.Actions)
        );
    }

    [Fact]
    public void TheSecondWheelOfSharedCodesNeverChanges() {
        Assert.Equal(
            "padshift:copy padshift:new_tab padshift:redo padshift:find " +
            "padshift:paste padshift:close_tab padshift:undo padshift:select_all",
            string.Join(' ', QuickMenuLayout.SecondDefault.Actions)
        );
    }

    [Fact]
    public void EveryActionHasAValidIdOfItsOwn() {
        Assert.All(BuiltInActions.All, a => Assert.True(BuiltInActions.IsActionId(a.Id)));
        Assert.Equal(BuiltInActions.All.Count, BuiltInActions.All.Select(a => a.Id).Distinct().Count());
        Assert.All(QuickMenuLayout.Default.Actions, a => Assert.NotNull(BuiltInActions.Find(a)));
    }
}
