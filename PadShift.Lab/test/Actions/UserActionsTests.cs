using Avalonia.Input;
using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Lab.Actions;
using PadShift.Lab.Storage;
using PadShift.Platform.Windows.Desktop;

namespace PadShift.Lab.Tests.Actions;

public sealed class UserActionsTests : IDisposable {
    private readonly List<string> _problems = [];
    private readonly string _root = Directory.CreateTempSubdirectory("padshift-test-").FullName;

    private string FilePath => Path.Combine(_root, "actions.json");

    public void Dispose() {
        Directory.Delete(_root, true);
    }

    private UserActions Open() {
        return new UserActions(new LabFolder(_root), _problems);
    }

    [Fact]
    public void ActionsAndTheirScriptsSurvive() {
        var actions = Open();
        foreach (var kind in Enum.GetValues<ActionKind>()) {
            Assert.NotNull(
                actions.Add(
                    kind.ToString(), kind, kind switch {
                        ActionKind.Sequence => "padshift:copy padshift:paste@500",
                        ActionKind.Wheel => "padshift:copy - - - padshift:paste - - -", _ => "ctrl+s"
                    }
                )
            );
        }

        actions.Rename(actions.All[0].Id, "Save");
        var reopened = Open();
        Assert.Equal(actions.All, reopened.All);
        Assert.Equal(3, Directory.GetFiles(Path.Combine(_root, "scripts")).Length);
        Assert.All(
            reopened.All.Where(a => a.IsScript), a => Assert.True(File.Exists(Path.Combine(_root, "scripts", a.Target)))
        );

        // The script may be the only copy, so it stays.
        reopened.Remove(reopened.All[^1].Id);
        Assert.Equal(6, Open().All.Count);
        Assert.Equal(3, Directory.GetFiles(Path.Combine(_root, "scripts")).Length);
        Assert.Empty(_problems);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"version":2,"actions":[]}""")]
    [InlineData("""{"version":1,"actions":[null]}""")]
    [InlineData("""{"version":1,"actions":[{"id":"calc","name":"a","kind":"keys","target":"a"}]}""")]
    [InlineData("""{"version":1,"actions":[{"id":"user:action/1","name":"a","kind":"magic","target":"a"}]}""")]
    [InlineData("""{"version":1,"actions":[{"id":"user:action/1","name":"a","kind":"sequence","target":"calc"}]}""")]
    [InlineData("""{"version":1,"actions":[{"id":"user:action/1","name":"a","kind":"wheel","target":"- - calc"}]}""")]
    [InlineData("""{"version":1,"actions":[{"id":"user:action/1","name":"a","kind":"cmd","target":"..\\x.cmd"}]}""")]
    [InlineData("""{"version":1,"actions":[{"id":"user:action/1","name":"a","kind":"cmd","target":"a & calc.cmd"}]}""")]
    [InlineData("""{"version":1,"actions":[{"id":"user:action/1","name":"a","kind":"bash","target":"a.cmd"}]}""")]
    public void UnusableFileIsReportedAndNeverReplaced(string content) {
        File.WriteAllText(FilePath, content);
        var actions = Open();
        Assert.Single(_problems);
        Assert.Null(actions.Add("x", ActionKind.Keys, "a"));
        Assert.Equal(content, File.ReadAllText(FilePath));
        Assert.Equal(2, _problems.Count);
    }

    [Fact]
    public void AMissingActionIsNamedAsMissing() {
        var map = ControlMap.Default.WithAction(PadControl.A, CustomAction.NewId());
        Assert.Equal("Missing action", Open().NameFor(PadControl.A, map));
        Assert.Null(Open().NameFor(PadControl.B, map));
    }

    [Fact]
    public void EveryKeyThatCanBeRecordedCanBePressed() {
        var recorded = Enum.GetValues<Key>().Distinct()
                           .Select(k => KeyText.Of(k, KeyModifiers.Control | KeyModifiers.Alt)).OfType<string>()
                           .ToList();
        Assert.True(recorded.Count > 80);
        Assert.All(recorded, name => Assert.Equal(3, KeyNames.Parse(name)?.Length));
        Assert.Equal([0x11, 0x10, 0x53], KeyNames.Parse("ctrl+shift+s")!.Select(k => (int) k));
        Assert.All(
            (string[]) ["", "ctrl+", "f25", "ctrl+ctrl", "calc", "a+b+c+d+e+f"], bad => Assert.Null(KeyNames.Parse(bad))
        );
        Assert.Equal("Ctrl + Page up", KeyText.Show("ctrl+page_up"));
    }
}
