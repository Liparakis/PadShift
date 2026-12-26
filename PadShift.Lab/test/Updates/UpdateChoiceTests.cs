using PadShift.Lab.Storage;
using PadShift.Lab.Updates;
using PadShift.Platform.Windows.Updates;

namespace PadShift.Lab.Tests.Updates;

public sealed class UpdateChoiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "padshift-" + Guid.NewGuid().ToString("N"));
    private readonly List<string> _problems = [];

    public UpdateChoiceTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void NobodyIsUpdatedWithoutAskingForIt() => Assert.Equal(UpdateChannel.Off, new LabFolder(_root).LoadUpdates(_problems));

    [Fact]
    public void TheChoiceIsKeptBesideTheTheme()
    {
        var folder = new LabFolder(_root);
        folder.SaveTheme("Light", 120, false);
        foreach (var channel in Enum.GetValues<UpdateChannel>())
        {
            folder.SaveUpdates(channel);
            Assert.Equal(channel, new LabFolder(_root).LoadUpdates(_problems));
        }

        Assert.Equal(("Light", 120, false), new LabFolder(_root).LoadTheme(_problems));
        Assert.Empty(_problems);
    }

    [Fact]
    public void AnUnknownChoiceIsReportedAndMeansOff()
    {
        var folder = new LabFolder(_root);
        File.WriteAllText(Path.Combine(_root, "app.json"), """{ "version": 1, "updates": "nightly" }""");
        Assert.Equal(UpdateChannel.Off, folder.LoadUpdates(_problems));
        Assert.Single(_problems);
    }

    [Theory]
    [InlineData(false, null, false, "installer")]
    [InlineData(true, "1.1.0", false, "1.1.0 is ready")]
    [InlineData(true, null, true, "tries again")]
    public void SettingsSaysWhatIsGoingOn(bool canUpdate, string? ready, bool hasFailed, string expected) =>
        Assert.Contains(expected, UpdateChoice.Describe(UpdateChannel.Release, canUpdate, "1.0.0", ready, hasFailed));
}
