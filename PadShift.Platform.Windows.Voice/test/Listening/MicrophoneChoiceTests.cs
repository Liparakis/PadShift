using PadShift.Platform.Windows.Voice.Listening;

namespace PadShift.Platform.Windows.Voice.Tests.Listening;

public sealed class MicrophoneChoiceTests : IDisposable {
    private readonly string _folder = Directory.CreateTempSubdirectory("padshift-choice-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void WithoutAChoiceItIsTheOneOfWindows() => Assert.Null(MicrophoneChoice.Read(_folder));

    [Fact]
    public void TheFirstLineIsTheChoice() {
        File.WriteAllText(Path.Combine(_folder, "microphone.txt"), "{0.0.1}.{a}\nMicrophone (Wireless Controller)");
        Assert.Equal("{0.0.1}.{a}", MicrophoneChoice.Read(_folder));
    }

    // Opens none: it is not found before that.
    [Fact]
    public void AChosenOneThatIsGoneIsNeverReplaced() =>
        Assert.Throws<InvalidOperationException>(() => new WaveMicrophone("{0.0.1}.{gone}"));
}
