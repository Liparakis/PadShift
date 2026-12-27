using PadShift.Core.Habits;
using PadShift.Core.Input;
using PadShift.Core.Scene;
using PadShift.Core.Settings;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Storage;

namespace PadShift.Lab.Tests.Storage;

public sealed class LabFolderTests : IDisposable {
    private readonly List<string> _problems = [];
    private readonly string _root = Directory.CreateTempSubdirectory("padshift-test-").FullName;

    public void Dispose() {
        Directory.Delete(_root, true);
    }

    [Fact]
    public void ControllerTypesDoNotShareProfiles() {
        var folder = new LabFolder(_root);
        folder.Save(ControllerType.DualSense, Profile("Couch", Abilities.Magnet));
        folder.Save(ControllerType.Xbox, Profile("Couch", Abilities.None));

        Assert.Equal(
            Abilities.Magnet, Assert.Single(folder.LoadConfigurations(ControllerType.DualSense, _problems)).Abilities
        );
        Assert.Equal(
            Abilities.None, Assert.Single(folder.LoadConfigurations(ControllerType.Xbox, _problems)).Abilities
        );
        Assert.Empty(folder.LoadConfigurations(ControllerType.DualShock4, _problems));
        Assert.Empty(_problems);
    }

    [Fact]
    public void OneControllerCanHaveManyProfiles() {
        var folder = new LabFolder(_root);
        for (var i = 0; i < 150; i++) {
            folder.Save(ControllerType.DualSense, Profile($"Profile {i}", Abilities.Jumps));
        }

        Assert.Equal(150, folder.LoadConfigurations(ControllerType.DualSense, _problems).Count);
    }

    [Fact]
    public void LayoutIsRememberedAndANewerOneIsKept() {
        var folder = new LabFolder(_root);
        Assert.Empty(folder.LoadLayout(_problems)!);
        folder.SaveLayout(new Dictionary<string, Place> { ["pointer"] = new(10, 20, 1.25, true) });
        Assert.Equal(new Place(10, 20, 1.25, true), Assert.Single(folder.LoadLayout(_problems)!).Value);
        Assert.Empty(_problems);

        File.WriteAllText(Path.Combine(_root, "layout.json"), "{\"version\":99,\"pieces\":{}}");
        Assert.Null(folder.LoadLayout(_problems));
        Assert.Single(_problems);
    }

    [Fact]
    public void LastUsedProfileIsRememberedForEachType() {
        var folder = new LabFolder(_root);
        Assert.Empty(folder.LoadLastUsed(_problems));
        folder.SaveLastUsed(
            new Dictionary<string, string>
                { [ControllerType.DualSense.Id] = "Couch", [ControllerType.Xbox.Id] = "Desk" }
        );
        Assert.Equal("Desk", new LabFolder(_root).LoadLastUsed(_problems)[ControllerType.Xbox.Id]);
        Assert.Empty(_problems);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"version":9,"profiles":{}}""")]
    public void UnusableLastUsedFileIsReported(string content) {
        File.WriteAllText(Path.Combine(_root, "last-used.json"), content);
        Assert.Empty(new LabFolder(_root).LoadLastUsed(_problems));
        Assert.Single(_problems);
    }

    [Fact]
    public void EveryTypeHasItsOwnFolder() {
        var folder = new LabFolder(_root);
        foreach (var type in ControllerType.All) folder.Save(type, Profile("Same", Abilities.Jumps));
        Assert.Equal(
            ControllerType.All.Count, Directory.GetFiles(_root, "Same.json", SearchOption.AllDirectories).Length
        );
    }

    [Fact]
    public void HabitsSurviveARestartAndHoldNoNames() {
        var (folder, before, after) = (new LabFolder(_root), new HabitMemory(), new HabitMemory());
        var item = new Target("1", 1, default, default, "Button", "Call Ann");
        before.Clicked(before.KeyOf("chat", item)!);
        before.Coach.Set(new Tuning(0.9, 1.1));
        before.IsOn = false;
        folder.SaveHabits(before);
        folder.LoadHabits(after, _problems);
        Assert.Empty(_problems);
        Assert.Equal((1, false, before.Coach.Tuning), (after.Count, after.IsOn, after.Coach.Tuning));
        Assert.Equal(before.KeyOf("chat", item), after.KeyOf("chat", item));
        Assert.DoesNotContain("Ann", File.ReadAllText(Path.Combine(_root, "habits.json")));
    }

    [Theory]
    [InlineData("nonsense")]
    [InlineData("""{"version":2}""")]
    [InlineData("""{"version":1,"key":"AAAA","items":{}}""")]
    [InlineData("""{"version":1,"key":"","items":{"a":[1]}}""")]
    public void AHabitsFileThatCannotBeReadIsKept(string content) {
        var folder = new LabFolder(_root);
        var path = Path.Combine(_root, "habits.json");
        File.WriteAllText(path, content);
        var memory = new HabitMemory();
        folder.LoadHabits(memory, _problems);
        folder.SaveHabits(memory);
        Assert.Single(_problems);
        Assert.Equal(content, File.ReadAllText(path));
    }

    private static LabConfiguration Profile(string name, Abilities abilities) {
        return new LabConfiguration(name, abilities, LabSettings.Default);
    }
}
