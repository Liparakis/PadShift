using PadShift.Lab.Storage;
using PadShift.Lab.Updates;
using PadShift.Platform.Windows.Updates;

namespace PadShift.Lab.Tests.Updates;

public sealed class UpdateChoiceTests : IDisposable {
    private readonly List<string> _problems = [];
    private readonly string _root = Path.Combine(Path.GetTempPath(), "padshift-" + Guid.NewGuid().ToString("N"));

    public UpdateChoiceTests() {
        Directory.CreateDirectory(_root);
    }

    public void Dispose() {
        Directory.Delete(_root, true);
    }

    [Fact]
    public void NobodyIsUpdatedWithoutAskingForIt() {
        Assert.Equal(
            UpdateChannel.Off, new LabFolder(_root).LoadUpdates(_problems)
        );
    }

    [Fact]
    public void TheChoiceIsKeptBesideTheTheme() {
        var folder = new LabFolder(_root);
        folder.SaveTheme("Light", 120, false);
        foreach (var channel in Enum.GetValues<UpdateChannel>()) {
            folder.SaveUpdates(channel);
            Assert.Equal(channel, new LabFolder(_root).LoadUpdates(_problems));
        }

        Assert.Equal(("Light", 120, false), new LabFolder(_root).LoadTheme(_problems));
        Assert.Empty(_problems);
    }

    [Fact]
    public void AnUnknownChoiceIsReportedAndMeansOff() {
        var folder = new LabFolder(_root);
        File.WriteAllText(Path.Combine(_root, "app.json"), """{ "version": 1, "updates": "nightly" }""");
        Assert.Equal(UpdateChannel.Off, folder.LoadUpdates(_problems));
        Assert.Single(_problems);
    }

    [Fact]
    public void ItSaysWhatIsGoingOn() {
        var state = new UpdateState(UpdateChannel.Release, true, "1.0.0");
        Assert.Contains("installer", UpdateChoice.Describe(state with { CanUpdate = false }));
        Assert.Contains("Looking", UpdateChoice.Describe(state with { IsChecking = true, Ready = "1.1.0" }));
        Assert.Contains("40 %", UpdateChoice.Describe(state with { IsChecking = true, Progress = 40 }));
        Assert.Contains(
            "1.1.0 is ready", UpdateChoice.Describe(state with { Ready = "1.1.0", LastCheck = DateTimeOffset.UtcNow })
        );
        Assert.Contains("tries again", UpdateChoice.Describe(state with { HasFailed = true }));
        Assert.Contains("newest", UpdateChoice.Describe(state with { LastCheck = DateTimeOffset.UtcNow }));
    }
}
