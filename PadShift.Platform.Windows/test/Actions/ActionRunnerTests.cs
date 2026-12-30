using PadShift.Platform.Windows.Actions;

namespace PadShift.Platform.Windows.Tests.Actions;

public sealed class ActionRunnerTests {
    [Theory]
    // Only the runtime, an SDK that is too old, one that fits, and a stand-in for .NET elsewhere.
    [InlineData(false, "host")]
    [InlineData(false, "host", "sdk", "sdk/8.0.426")]
    [InlineData(true, "host", "sdk/8.0.426", "sdk/10.0.402")]
    [InlineData(true)]
    public void AScriptInCSharpNeedsTheSdk(bool expected, params string[] folders) {
        var dotnet = Directory.CreateTempSubdirectory("padshift-");
        try {
            foreach (var folder in folders) dotnet.CreateSubdirectory(folder);
            Assert.Equal(expected, ActionRunner.CanRunSource(dotnet.FullName));
        } finally {
            dotnet.Delete(true);
        }
    }
}
