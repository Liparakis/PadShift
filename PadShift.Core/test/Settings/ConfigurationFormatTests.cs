using PadShift.Core.Input;
using PadShift.Core.Settings;

namespace PadShift.Core.Tests.Settings;

public class ConfigurationFormatTests {
    [Fact]
    public void EveryParameterSurvivesSavingAndLoading() {
        var settings = ParameterCatalog.All.Aggregate(LabSettings.Default, (s, p) => p.Apply(s, p.Minimum + p.Step));
        var loaded = ConfigurationFormat.Read(
            ConfigurationFormat.Write(new LabConfiguration("Test", Abilities.Magnet, settings))
        );
        Assert.Equal(settings, loaded.Settings);
        Assert.Equal((Abilities.Magnet, "Test"), (loaded.Abilities, loaded.Name));
    }

    [Fact]
    public void EveryMixSurvivesAndTheOldThreeKeepTheirFormat() {
        for (var mix = Abilities.None; mix <= (Abilities.Magnet | Abilities.Slowdown | Abilities.Jumps); mix++) {
            var json = ConfigurationFormat.Write(new LabConfiguration("x", mix, LabSettings.Default));
            Assert.Equal(mix, ConfigurationFormat.Read(json).Abilities);
            Assert.Equal(json.Contains("\"model\""), json.Contains("\"version\": 3"));
        }

        Assert.Equal(Abilities.None, ConfigurationFormat.Read("""{"version":3,"model":"cursor"}""").Abilities);
        Assert.Equal(
            Abilities.Magnet | Abilities.Slowdown | Abilities.Jumps,
            ConfigurationFormat.Read("""{"version":1,"model":"magnetic"}""").Abilities
        );
        Assert.Throws<ConfigurationFormatException>(() =>
            ConfigurationFormat.Read("""{"version":5,"abilities":["fly"]}""")
        );
        Assert.Throws<ConfigurationFormatException>(() => ConfigurationFormat.Read("""{"version":5}"""));
    }

    [Fact]
    public void AnAimProfileStillOpensAndDropsWhatWasRemoved() {
        var loaded = ConfigurationFormat.Read(
            """{"version":3,"model":"aim","parameters":{"aim.reach":900,"pointer.speed":800,"future.thing":1}}"""
        );
        Assert.Equal((Abilities.Jumps, 800), (loaded.Abilities, loaded.Settings.PointerSpeed));
        Assert.Equal("future.thing", Assert.Single(loaded.Unknown).Key);
    }

    [Fact]
    public void RemappedControlsSurviveAndOldFilesHaveNone() {
        var map = ControlMap.Default.Assign(PadControl.A, PadControl.B).Assign(PadControl.LeftStick, PadControl.DPad);
        var json = ConfigurationFormat.Write(
            new LabConfiguration("x", Abilities.Jumps, LabSettings.Default with { Controls = map })
        );
        Assert.Equal(map, ConfigurationFormat.Read(json).Settings.Controls);
        Assert.Contains("\"d_pad\": \"left_stick\"", json);
        Assert.Equal(
            ControlMap.Default, ConfigurationFormat.Read("""{"version":1,"model":"hybrid"}""").Settings.Controls
        );
    }

    [Fact]
    public void DirectionsAndExtraButtonsSurvive() {
        var map = ControlMap.Default.Assign(PadControl.RightStickUp, PadControl.RightStickDown)
                            .Assign(PadControl.LeftPaddle1, PadControl.A).Assign(PadControls.Extra(2), PadControl.A);
        var json = ConfigurationFormat.Write(
            new LabConfiguration("x", Abilities.Jumps, LabSettings.Default with { Controls = map })
        );
        Assert.Equal(map, ConfigurationFormat.Read(json).Settings.Controls);
        Assert.Contains("\"left_paddle_1\": \"a\"", json);
    }

    [Fact]
    public void CatalogCoversEverySettingWithValidDefaults() {
        Assert.Equal(ParameterCatalog.All.Count, ParameterCatalog.All.DistinctBy(p => p.Id).Count());
        Assert.All(ParameterCatalog.All, p => Assert.InRange(p.Default, p.Minimum, p.Maximum));
        var settings = typeof(LabSettings).GetProperties().Count(p => p.PropertyType == typeof(double));
        Assert.Equal(settings, ParameterCatalog.All.Count);
    }

    [Fact]
    public void ValuesOutOfRangeAreLimitedAndUnknownOnesKept() {
        var loaded = ConfigurationFormat.Read(
            """{"version":1,"name":"x","model":"hybrid","parameters":{"pointer.speed":1e9,"future.thing":3}}"""
        );
        Assert.Equal(5000, loaded.Settings.PointerSpeed);
        Assert.Contains("future.thing", ConfigurationFormat.Write(loaded));
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"version":10,"model":"hybrid"}""")]
    [InlineData("""{"version":1,"model":"99"}""")]
    [InlineData("""{"version":2,"model":"hybrid","controls":{"a":"b"}}""")]
    [InlineData("""{"version":2,"model":"hybrid","controls":{"a":"view","view":"a"}}""")]
    [InlineData("""{"version":2,"model":"hybrid","controls":{"a":null}}""")]
    [InlineData("""{"version":3,"model":"hybrid","controls":{"a":"left_paddle_1"}}""")]
    [InlineData("""{"version":3,"model":"hybrid","controls":{"left_stick_up":"d_pad_up"}}""")]
    public void InvalidFilesAreRefusedClearly(string json) {
        Assert.Throws<ConfigurationFormatException>(() => ConfigurationFormat.Read(json));
    }
}
