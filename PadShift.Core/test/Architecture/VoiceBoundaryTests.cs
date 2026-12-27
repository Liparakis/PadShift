using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace PadShift.Core.Tests.Architecture;

/// <summary>Holds the boundary from docs/VOICE.md: only messages connect voice to the rest of PadShift.</summary>
public partial class VoiceBoundaryTests {
    [Theory]
    [InlineData("PadShift.Core", "")]
    [InlineData("PadShift.Voice", "")]
    [InlineData("PadShift.Platform.Windows.Voice", "PadShift.Voice")]
    [InlineData("PadShift.Platform.Windows", "PadShift.Core PadShift.Voice")]
    public void APackageUsesOnlyWhatItMay(string package, string allowed) {
        Assert.Equal(
            allowed, string.Join(' ', References(package).Order())
        );
    }

    [Fact]
    public void NothingButItsTestsUsesTheVoiceProcess() {
        Assert.DoesNotContain("PadShift.Platform.Windows.Voice", References("PadShift.Lab"));
    }

    [Fact]
    public void TheSpeechEnginesStayInTheVoiceProcess() {
        foreach (var package in new[]
                     { "PadShift.Core", "PadShift.Voice", "PadShift.Platform.Windows", "PadShift.Lab" })
            Assert.DoesNotMatch("(?i)whisper|sherpa|onnx", Project(package));
    }

    private static IEnumerable<string> References(string package) {
        return ProjectReference().Matches(Project(package)).Select(m => m.Groups[1].Value);
    }

    private static string Project(string package, [CallerFilePath] string here = "") {
        return File.ReadAllText(Path.Combine(Path.GetDirectoryName(here)!, "../../..", package, package + ".csproj"));
    }

    [GeneratedRegex(@"<ProjectReference Include=""[^""]*?([\w.]+)\.csproj""")]
    private static partial Regex ProjectReference();
}
