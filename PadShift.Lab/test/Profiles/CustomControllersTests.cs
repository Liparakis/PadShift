using PadShift.Core.Diagnostics;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Lab.Profiles;
using PadShift.Lab.Storage;

namespace PadShift.Lab.Tests.Profiles;

public sealed class CustomControllersTests : IDisposable {
    private static readonly ControllerDevice Scuf = new(
        "00ab", "Scuf", ControllerType.Xbox, [PadControl.LeftPaddle1, PadControl.RightPaddle1]
    );

    private static readonly ControllerType Mine = ControllerType.Custom(Scuf.Key, "Mine", Scuf.Kind, Scuf.Extras);
    private readonly List<string> _problems = [];
    private readonly string _root = Directory.CreateTempSubdirectory("padshift-test-").FullName;
    private readonly LabSession _session = new(null!, null!, new LabTimings());

    private string FilePath => Path.Combine(_root, "controllers.json");

    public void Dispose() {
        Directory.Delete(_root, true);
    }

    private ProfileLibrary Open(ControllerType type) {
        return new ProfileLibrary(new LabFolder(_root), _session, type, _problems);
    }

    [Fact]
    public void SetUpControllerIsRecognizedAgainWithItsOwnProfiles() {
        var library = Open(ControllerType.Xbox);
        library.Change("Speed", p => p with { Settings = p.Settings with { PointerSpeed = 2000 } });
        library.SetUp(Mine);
        library.Connect(Mine);
        Assert.Equal(2000, library.Current.Settings.PointerSpeed);
        library.Change(
            "Paddle",
            p => p with {
                Settings = p.Settings with {
                    Controls = p.Settings.Controls.Assign(PadControl.LeftPaddle1, PadControl.A)
                }
            }
        );
        library.Flush();

        var reopened = Open(ControllerType.Xbox);
        var found = reopened.Controllers.Of(Scuf);
        Assert.Equal(("Mine", ControllerType.Xbox), (found.Name, found.Look));
        Assert.Equal(Scuf.Extras, found.Extras);
        Assert.Equal(PadControl.LeftPaddle1, reopened.Current.Settings.Controls.RoleOf(PadControl.LeftPaddle1));
        reopened.Connect(found);
        Assert.Equal(PadControl.A, reopened.Current.Settings.Controls.RoleOf(PadControl.LeftPaddle1));
        Assert.Equal(ControllerType.Xbox, reopened.Controllers.Of(Scuf with { Key = "00ac" }));
        Assert.Empty(_problems);
    }

    [Fact]
    public void RemovedControllerFallsBackAndFindsItsProfilesLater() {
        var library = Open(ControllerType.Xbox);
        library.SetUp(Mine);
        library.Connect(Mine);
        library.Create("Couch", library.Current);
        library.Forget(Mine);
        Assert.Equal((ControllerType.Xbox, ControllerType.Xbox), (library.Connected, library.Shown));

        var reopened = Open(ControllerType.Xbox);
        Assert.Empty(reopened.Controllers.All);
        reopened.SetUp(Mine);
        Assert.Equal(2, reopened.CountOf(Mine));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"version":2,"controllers":[]}""")]
    [InlineData("""{"version":1,"controllers":[{"device":"../../x","name":"a","look":"padshift:controller/xbox"}]}""")]
    [InlineData("""{"version":1,"controllers":[{"device":"ab","name":"a","look":"nothing"}]}""")]
    [InlineData("""{"version":1,"controllers":[null]}""")]
    public void UnusableFileIsReportedAndNeverReplaced(string content) {
        File.WriteAllText(FilePath, content);
        var library = Open(ControllerType.Xbox);
        Assert.Single(_problems);
        library.SetUp(Mine);
        Assert.Equal(content, File.ReadAllText(FilePath));
        Assert.Equal(2, _problems.Count);
    }

    [Fact]
    public void SuggestedNamesFitAndAreFree() {
        var controllers = new CustomControllers(new LabFolder(_root), _problems);
        var first = controllers.SuggestName("A controller with a very long name");
        controllers.Put(ControllerType.Custom("01", first, ControllerType.Xbox360, []));
        var second = controllers.SuggestName("A controller with a very long name");
        Assert.NotEqual(first, second);
        Assert.All((string[]) [first, second], n => Assert.InRange(n.Length, 1, ProfileLibrary.LongestName));
        Assert.NotNull(controllers.NameProblem(first, Mine));
        Assert.Null(controllers.NameProblem(second, Mine));
    }
}
