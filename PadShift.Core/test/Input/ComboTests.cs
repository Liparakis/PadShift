using PadShift.Core.Input;
using PadShift.Core.Settings;
using PadShift.Core.Tests.Fixtures;

namespace PadShift.Core.Tests.Input;

public class ComboTests {
    private const PadButtons Lb = PadButtons.LeftBumper;

    private static (SessionHarness Lab, List<string> Ran) Start(params string[] combos) {
        var lab = new SessionHarness();
        var ran = new List<string>();
        lab.Lab.ActionRequested += id => ran.Add(id["user:action/".Length..]);
        lab.Lab.Settings = LabSettings.Default with {
            Controls = combos.Select((c, i) => (c, i)).Aggregate(
                ControlMap.Default, (m, c) => m.WithCombo(PadCombo.Find(c.c)!, $"user:action/0{c.i}")
            )
        };
        lab.Idle(0.05);
        return (lab, ran);
    }

    private static PadState Down(PadButtons buttons, float leftTrigger = 0) {
        return new PadState { Buttons = buttons, LeftTrigger = leftTrigger };
    }

    [Fact]
    public void ALongComboRunsOnItsLastButtonAndNothingElseHappens() {
        var (lab, ran) = Start("left_bumper+left_trigger+left_stick_click+x");
        lab.Hold(Down(Lb), 0.1);
        lab.Hold(Down(Lb, 0.3f), 0.02);
        lab.Hold(Down(Lb, 1), 0.1);
        lab.Hold(Down(Lb | PadButtons.LeftStick, 1), 0.1);
        Assert.Empty(ran);
        lab.Hold(Down(Lb | PadButtons.LeftStick | PadButtons.X, 1), 0.1);
        Assert.Equal(["00"], ran);
        lab.Idle(1);
        Assert.Equal(["00"], ran);
        Assert.Empty(lab.Log);
    }

    [Fact]
    public void TheOrderMattersAndButtonsBetweenCanBeLetGo() {
        var (lab, ran) = Start("left_bumper+x+y", "left_bumper+y+x", "left_bumper+x+x+b");
        foreach (var way in new[] {
                     new[] { PadButtons.X, PadButtons.Y }, [PadButtons.Y, PadButtons.X],
                     [PadButtons.X, PadButtons.X, PadButtons.B]
                 }) {
            lab.Hold(Down(Lb), 0.05);
            foreach (var button in way) {
                lab.Hold(Down(Lb | button), 0.05);
                lab.Hold(Down(Lb), 0.05);
            }

            lab.Idle(0.6);
        }

        Assert.Equal(["00", "01", "02"], ran);
        Assert.Empty(lab.Log);
    }

    [Fact]
    public void TheFirstButtonIsReadyAgainWhileItIsHeld() {
        var (lab, ran) = Start("left_bumper+x");
        for (var i = 0; i < 3; i++) {
            lab.Hold(Down(Lb), 0.05);
            lab.Hold(Down(Lb | PadButtons.X), 0.05);
        }

        lab.Idle(0.6);
        Assert.Equal(["00", "00", "00"], ran);
        Assert.Empty(lab.Log);
    }

    [Fact]
    public void AShorterComboWaitsForTheLongerOneAndStillRuns() {
        var (lab, ran) = Start("left_bumper+x", "left_bumper+x+y");
        lab.Hold(Down(Lb), 0.05);
        lab.Hold(Down(Lb | PadButtons.X), 0.1);
        Assert.Empty(ran);
        lab.Hold(Down(Lb | PadButtons.X | PadButtons.Y), 0.1);
        Assert.Equal(["01"], ran);
        lab.Idle(0.1);

        // After a pause, or at once when the first button is let go.
        lab.Hold(Down(Lb), 0.05);
        lab.Hold(Down(Lb | PadButtons.X), 0.6);
        Assert.Equal(["01", "00"], ran);
        lab.Idle(0.1);
        lab.Hold(Down(Lb), 0.05);
        lab.Hold(Down(Lb | PadButtons.X), 0.05);
        lab.Idle(0.02);
        Assert.Equal(["01", "00", "00"], ran);
    }

    [Theory]
    [InlineData("left_bumper+x+y", PadButtons.LeftBumper, "PreviousTab")]
    [InlineData("b+x", PadButtons.B, "Back down,Back up")]
    [InlineData("a+x", PadButtons.A, "Primary down,Primary up")]
    [InlineData("right_bumper+a", PadButtons.RightBumper, "NextTab")]
    [InlineData("menu+a", PadButtons.Menu, "StartMenu")]
    public void TheFirstButtonAloneKeepsItsJob(string combo, PadButtons button, string expected) {
        var (lab, ran) = Start(combo);
        lab.Tap(button);
        lab.Idle(0.6);
        Assert.Equal(expected, string.Join(",", lab.Log));
        Assert.Empty(ran);
    }

    [Fact]
    public void OtherButtonsStillWorkWithTheFirstOneAndAWrongOrderRunsNothing() {
        var (lab, ran) = Start("left_bumper+x+y");
        lab.Hold(Down(Lb), 0.05);
        lab.Hold(Down(Lb | PadButtons.Y), 0.05);
        lab.Idle(0.1);
        Assert.Equal(["maximize"], lab.Log);
        Assert.Empty(ran);

        // A wrong button in the middle does nothing, since it was meant as part of a combo.
        lab.Log.Clear();
        lab.Hold(Down(Lb), 0.05);
        lab.Hold(Down(Lb | PadButtons.X), 0.05);
        lab.Hold(Down(Lb | PadButtons.X | PadButtons.A), 0.05);
        lab.Idle(0.6);
        Assert.Empty(lab.Log);
        Assert.Empty(ran);
    }

    [Fact]
    public void DraggingStillWorksWithTheFirstButtonAfterAMoment() {
        var (lab, _) = Start("a+x");
        lab.Hold(Down(PadButtons.A), 0.6);
        Assert.Equal(["Primary down"], lab.Log);
        lab.Idle(0.1);
        Assert.Equal(["Primary down", "Primary up"], lab.Log);
    }

    [Fact]
    public void ADisconnectInTheMiddleRunsNothing() {
        var (lab, ran) = Start("left_bumper+x", "left_bumper+x+y");
        lab.Hold(Down(Lb), 0.05);
        lab.Hold(Down(Lb | PadButtons.X), 0.05);
        lab.Hold(null, 1);
        lab.Idle(1);
        Assert.Empty(ran);
        Assert.Empty(lab.Log);
    }

    [Fact]
    public void AreSavedAndSharedAndOldPairsWorkInBothOrders() {
        var map = ControlMap.Default
                            .WithCombo(PadCombo.Find("left_bumper+left_trigger+left_stick_click+x")!, "user:action/01")
                            .WithCombo(PadCombo.Find("x+left_bumper")!, "padshift:copy");
        var profile = new LabConfiguration("x", Abilities.Jumps, LabSettings.Default with { Controls = map });
        Assert.Equal(map, ConfigurationFormat.Read(ConfigurationFormat.Write(profile)).Settings.Controls);
        Assert.Equal(map, ShareCode.Read(ShareCode.Write(profile)).Settings.Controls);
        Assert.Single(map.WithoutCombos(PadControl.X).Combos);

        var old = ConfigurationFormat.Read(
            """{"version":7,"model":"hybrid","parameters":{"button.together":90},"gestures":{"together:b+x":"padshift:copy"}}"""
        );
        Assert.Equal(["b+x", "x+b"], old.Settings.Controls.Combos.Select(c => c.Combo.Id));
        Assert.Empty(old.Unknown);
    }

    [Fact]
    public void WhileRecordingButtonsDoNothingAndNothingStaysPressed() {
        var (lab, ran) = Start("left_bumper+y");
        lab.Lab.IsAppInFront = true;
        var commands = 0;
        lab.Lab.AppCommandRequested += _ => commands++;
        lab.Idle(0.1);
        lab.Lab.IsRecording = true;
        lab.Hold(Down(Lb), 0.1);
        lab.Hold(Down(Lb | PadButtons.X | PadButtons.Y) with { RightTrigger = 1 }, 0.1);
        lab.Hold(Down(PadButtons.X), 0.1);

        // What is still held when it ends is no new press.
        lab.Lab.IsRecording = false;
        lab.Hold(Down(PadButtons.X), 0.1);
        lab.Idle(0.6);
        Assert.Equal(0, commands);
        Assert.Empty(ran);
        Assert.Empty(lab.Log);
        lab.Tap(PadButtons.X);
        Assert.Equal(1, commands);
    }

    [Theory]
    [InlineData("a")]
    [InlineData("a+a")]
    [InlineData("a+b+a")]
    [InlineData("a+left_stick")]
    [InlineData("a+nope")]
    [InlineData("a+")]
    [InlineData("a+b+b+b+b+b+b+b+b+b+b+b+b+b+b+b+b")]
    public void ImpossibleOnesAreRefused(string combo) {
        Assert.Throws<ConfigurationFormatException>(() => ConfigurationFormat.Read(
                """{"version":8,"model":"hybrid","combos":{"COMBO":"padshift:copy"}}""".Replace("COMBO", combo)
            )
        );
    }

    [Fact]
    public void TheLargestProfileFitsInAFile() {
        var buttons = new[] { PadControl.RightStickClick, PadControl.LeftStickClick };
        var combos = Enumerable.Range(0, ControlMap.MostCombos + 1).Select(i => PadCombo.Of(
                [
                    PadControl.RightTrigger,
                    .. Enumerable.Range(0, PadCombo.Longest - 1).Select(b => buttons[(i >> b) & 1])
                ]
            )!
        ).ToList();
        var map = ControlMap.FromChanges(
            new Dictionary<PadControl, PadControl>(), new Dictionary<PadControl, string>(), null,
            combos.Take(ControlMap.MostCombos).ToDictionary(c => c, _ => "user:action/0123456789abcdef0123456789abcdef")
        )!;
        Assert.Same(map, map.WithCombo(combos[^1], "padshift:copy"));
        var profile = new LabConfiguration("x", Abilities.Jumps, LabSettings.Default with { Controls = map });
        var text = ConfigurationFormat.Write(profile);
        Assert.InRange(text.Length, 1, 230 * 1024);
        Assert.Equal(map, ConfigurationFormat.Read(text).Settings.Controls);
        Assert.Throws<ConfigurationFormatException>(() => ShareCode.Write(profile));
    }
}
