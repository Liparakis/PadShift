using System.Runtime.InteropServices;
using PadShift.Platform.Windows.Speech;

namespace PadShift.Platform.Windows.Tests.Speech;

public sealed class VoiceMicrophonesTests : IDisposable {
    private static readonly VoiceMicrophone Controller = new("{0.0.1}.{a}", "Microphone (Wireless Controller)");
    private readonly string _folder = Directory.CreateTempSubdirectory("padshift-microphones-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void TheChoiceIsKeptWithItsName() {
        var microphones = new VoiceMicrophones(_folder, () => [Controller]);
        Assert.Null(microphones.Chosen);
        microphones.Use(Controller);
        Assert.Equal(Controller, new VoiceMicrophones(_folder, () => []).Chosen);
        // The voice program reads the first line.
        Assert.Equal(Controller.Id, File.ReadLines(Path.Combine(_folder, "microphone.txt")).First());
        microphones.Use(null);
        Assert.Null(new VoiceMicrophones(_folder, () => []).Chosen);
    }

    [Fact]
    public void AChosenOneThatIsUnpluggedStaysChosen() {
        IReadOnlyList<VoiceMicrophone> connected = [Controller];
        var microphones = new VoiceMicrophones(_folder, () => connected);
        microphones.Use(Controller);
        connected = [];
        microphones.Find();
        Assert.Empty(microphones.Connected);
        Assert.Equal(Controller, microphones.Chosen);
    }

    [Fact]
    public void WithoutSoundThereIsNoneToChoose() {
        var microphones = new VoiceMicrophones(_folder, () => throw new COMException());
        microphones.Find();
        Assert.Empty(microphones.Connected);
    }
}
