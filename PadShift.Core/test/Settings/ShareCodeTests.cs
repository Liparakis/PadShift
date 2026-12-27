using PadShift.Core.Input;
using PadShift.Core.Settings;

namespace PadShift.Core.Tests.Settings;

public class ShareCodeTests {
    private static readonly LabConfiguration Plain = new("Couch", Abilities.Jumps, LabSettings.Default);

    private static LabConfiguration Everything() {
        return new LabConfiguration(
                "Everything", Abilities.Magnet | Abilities.Slowdown | Abilities.Jumps,
                ParameterCatalog.All.Aggregate(
                    LabSettings.Default, (s, p) => p.Apply(s, p.Minimum + (p.Maximum - p.Minimum) / 3)
                ) with {
                    Controls = ControlMap.Default.Assign(PadControl.A, PadControl.B)
                                         .Assign(PadControl.LeftPaddle1, PadControl.DPadUp)
                }
            )
            { Unknown = new Dictionary<string, double> { ["future.thing"] = 0.1 } };
    }

    private static void AssertSame(LabConfiguration expected, LabConfiguration actual) {
        Assert.Equal(ConfigurationFormat.Write(expected), ConfigurationFormat.Write(actual));
    }

    [Fact]
    public void ACodeGivesBackExactlyTheSameProfile() {
        foreach (var profile in new[] { Plain, Everything() }) {
            var code = ShareCode.Write(profile);
            AssertSame(profile, ShareCode.Read(code));
            Assert.Equal(code, ShareCode.Write(ShareCode.Read(code)));
            Assert.All(code, c => Assert.True(char.IsAsciiLetterOrDigit(c)));
        }
    }

    [Fact]
    public void EveryDifferenceGivesAnotherCode() {
        var profiles = ParameterCatalog.All.Select(p =>
                                           Plain with {
                                               Settings = p.Apply(
                                                   Plain.Settings, p.Default == p.Minimum ? p.Maximum : p.Minimum
                                               )
                                           }
                                       )
                                       .Concat(
                                           [
                                               Plain, Plain with { Name = "Sofa" },
                                               Plain with { Abilities = Abilities.None }
                                           ]
                                       ).ToList();
        Assert.Equal(profiles.Count, profiles.Select(ShareCode.Write).Distinct().Count());
    }

    [Fact]
    public void SpacesAndLineBreaksAreIgnored() {
        AssertSame(Plain, ShareCode.Read($" {ShareCode.Write(Plain).Insert(20, "\r\n ")}\n"));
    }

    [Fact]
    public void AnyWrongMissingOrSwappedLetterIsNoticed() {
        var code = ShareCode.Write(Plain);
        for (var i = 0; i < code.Length; i++) {
            var wrong = code.Remove(i, 1).Insert(i, code[i] == 'x' ? "y" : "x");
            Assert.Throws<ConfigurationFormatException>(() => ShareCode.Read(wrong));
            Assert.Throws<ConfigurationFormatException>(() => ShareCode.Read(code.Remove(i, 1)));
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("hello")]
    [InlineData("PADSHIFT1")]
    [InlineData("PADSHIFT1!")]
    [InlineData("PADSHIFT2abc")]
    public void OtherTextIsRefused(string text) {
        Assert.Throws<ConfigurationFormatException>(() => ShareCode.Read(text));
    }

    [Fact]
    public void HugeCodesAndProfilesAreRefused() {
        Assert.Throws<ConfigurationFormatException>(() => ShareCode.Read("PADSHIFT1" + new string('z', 9000)));
        Assert.Throws<ConfigurationFormatException>(() => ShareCode.Read("PADSHIFT1" + new string('z', 9_000_000)));
        var huge = Plain with { Unknown = Enumerable.Range(0, 2000).ToDictionary(i => $"future.{i}", i => (double) i) };
        Assert.Throws<ConfigurationFormatException>(() => ShareCode.Write(huge));
    }

    // If this fails, codes that people already shared now mean something else. A changed default or a changed
    // format needs a new prefix. See the remarks of ShareCode.
    [Fact]
    public void CodesThatWereSharedKeepTheirMeaning() {
        const string shared =
            "PADSHIFT11fy0pcLqntCLKAGUw6ZeX6CNu2t6e0rL9peosSvBkkBas3TGTMDHBso0duK7h3Nyoucw01dj6OkffUxTHWmG";
        // Made when aiming still existed. It now jumps instead.
        AssertSame(Plain, ShareCode.Read(shared));
        Assert.Equal(
            "PADSHIFT11u2sGPCNBwWgDdaVok8lx9vvWWUQmw6vJ2ocRaX0OJ481CrnfWVLjo9VMUUiXy1OIaGIulSv5S2nlVsk3CrHb70t",
            ShareCode.Write(Plain)
        );
        AssertSame(
            Plain,
            ShareCode.Read(
                "PADSHIFT11u2sGPCNBwWgDdaVok8lx9vvWWUQmw6vJ2ocRaX0OJ481CrnfWVLjo9VMUUiXy1OIaGIulSv5S2nlVsk3CrHb70t"
            )
        );
        Assert.Equal(
            "pointer.speed=1500 pointer.curve=1.8 pointer.accel_boost=0.6 pointer.accel_time=0.5 pointer.smoothing=20 " +
            "pointer.precision=0.25 stick.left_inner=0.12 stick.left_outer=0.95 stick.right_inner=0.12 stick.right_outer=0.95 " +
            "magnet.radius=60 magnet.slowdown=0.5 magnet.pull=0.35 magnet.escape=0.85 magnet.settle=120 jump.distance=1 " +
            "jump.alignment=2.5 jump.overlap=0.5 jump.cone=65 jump.repeat_delay=350 jump.repeat_interval=120 jump.repeat_accel=0.92 " +
            "jump.repeat_fastest=55 click.press=0.45 " +
            "click.release=0.3 click.hold=90 click.breakout=0.3 button.chord_stick=0.35 button.escape_hold=400 button.close_hold=500 button.menu_hold=220 button.gesture_hold=450 button.double_tap=250 button.combo_pause=400 " +
            "scroll.speed=14 scroll.curve=2 window.move=1600 window.resize=1200 window.handle=40 window.edge=60 feedback.thickness=3 " +
            "feedback.animation=80 feedback.guide=250 feedback.rumble=0.35 feedback.rumble_clicks=1 feedback.rumble_steps=1 feedback.rumble_ends=1 wheel.size=1 wheel.place=0 touchpad.speed=0 gyro.speed=0 trigger.resistance=0 trigger.resistance_left=0 trigger.vibration=0 discovery.enabled=1 discovery.call_budget=8 " +
            "discovery.duty=10 discovery.burst=400 discovery.quiet=80 discovery.idle=5 discovery.verify=30 safety.fullscreen=1",
            string.Join(' ', ParameterCatalog.All.Select(p => FormattableString.Invariant($"{p.Id}={p.Default}")))
        );
    }
}
