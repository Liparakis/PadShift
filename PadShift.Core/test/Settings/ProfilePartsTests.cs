using PadShift.Core.Input;
using PadShift.Core.Settings;

namespace PadShift.Core.Tests.Settings;

public class ProfilePartsTests {
    private static readonly LabConfiguration General = new("Default", Abilities.Jumps, LabSettings.Default);

    private static LabConfiguration Busy => With(
        General with {
            Abilities = Abilities.Magnet,
            Settings = LabSettings.Default with {
                PointerSpeed = 900, Menu = QuickMenuLayout.Default.With(2, null),
                SecondMenu = QuickMenuLayout.SecondDefault.With(5, null)
            }
        },
        m => m.Assign(PadControl.A, PadControl.B).WithAction(PadControl.Y, "padshift:copy")
              .WithGesture(new PadGesture(GestureKind.Hold, PadControl.X), "padshift:undo").WithCombo(
                  PadCombo.Find("left_bumper+x+y")!, "padshift:paste"
              )
    );

    private static LabConfiguration With(LabConfiguration profile, Func<ControlMap, ControlMap> change) {
        return profile with { Settings = profile.Settings with { Controls = change(profile.Settings.Controls) } };
    }

    [Fact]
    public void TakingEveryDifferenceMakesTwoProfilesTheSame() {
        var parts = ProfileParts.Differences(General, Busy);
        Assert.Equal(Enum.GetValues<PartKind>(), parts.Select(p => p.Kind).Distinct());
        Assert.Equal(Busy, ProfileParts.Take(General, Busy, parts.ToList()));
        Assert.Equal(General, ProfileParts.Take(Busy, General, parts.ToList()));
        Assert.Empty(ProfileParts.Differences(Busy, Busy));
    }

    [Fact]
    public void EachPartCanBeTakenAlone() {
        foreach (var part in ProfileParts.Differences(General, Busy))
            Assert.Equal([part], ProfileParts.Differences(General, ProfileParts.Take(General, Busy, [part])));
    }

    [Fact]
    public void PartsThatDoNotFitTogetherLeaveTheButtonsAlone() {
        // The follower has a hold on RB. The one it follows makes RB the window button, whose hold is taken.
        var hold = new PadGesture(GestureKind.Hold, PadControl.RightBumper);
        var follower = With(General, m => m.WithGesture(hold, "padshift:copy"));
        var after = With(General, m => m.Assign(PadControl.RightBumper, PadControl.LeftBumper));
        Assert.Equal(follower, ProfileParts.Follow(follower, General, after));
    }
}
