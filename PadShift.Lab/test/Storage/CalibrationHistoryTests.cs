using PadShift.Core.Settings;
using PadShift.Lab.Storage;

namespace PadShift.Lab.Tests.Storage;

public sealed class CalibrationHistoryTests : IDisposable {
    private static readonly DateTime Now = new(2026, 12, 26, 14, 5, 0);
    private readonly string _root = Directory.CreateTempSubdirectory("padshift-history-").FullName;

    public void Dispose() {
        Directory.Delete(_root, true);
    }

    private static LabSettings Speed(double speed) {
        return LabSettings.Default with { PointerSpeed = speed };
    }

    [Fact]
    public void GoesBackToAnEarlierTestAndToTheStart() {
        new CalibrationHistory(_root).Add("a", Speed(1000), Speed(1200), Now);
        new CalibrationHistory(_root).Add("a", Speed(1200), Speed(1400), Now.AddDays(1));
        var current = Speed(1400) with { ScrollSpeed = 7 };
        var past = new CalibrationHistory(_root).For("a", current);
        Assert.Equal(["26 Dec, 14:05", "Before the first test"], past.Select(p => p.Name));
        Assert.Equal(Speed(1000) with { ScrollSpeed = 7 }, past[1].ApplyTo(current));
        Assert.Empty(new CalibrationHistory(_root).For("b", current));
    }

    [Fact]
    public void KeepsTheStartAndTheLatestFew() {
        var history = new CalibrationHistory(_root);
        for (var i = 0; i < 20; i++) history.Add("a", Speed(1000), Speed(1100 + i * 50), Now.AddDays(i));
        var past = history.For("a", Speed(500));
        Assert.Equal(6, past.Count);
        Assert.True(past[^1].IsStart);
    }

    [Theory]
    [InlineData("{ broken")]
    [InlineData("""{"version":99,"entries":[]}""")]
    public void LeavesAFileItCannotReadAlone(string text) {
        var path = Path.Combine(_root, "calibrations.json");
        File.WriteAllText(path, text);
        var history = new CalibrationHistory(_root);
        history.Add("a", Speed(1000), Speed(1200), Now);
        Assert.Empty(history.For("a", Speed(1)));
        Assert.Equal(text, File.ReadAllText(path));
    }

    [Fact]
    public void ADamagedNumberStaysWithinTheLimits() {
        var damaged = new PastCalibration(
            Now, "a", false, new Dictionary<string, double> { ["pointer.speed"] = 1e9, ["scroll.speed"] = 1 }
        );
        Assert.Equal(Speed(5000), damaged.ApplyTo(LabSettings.Default));
    }
}
