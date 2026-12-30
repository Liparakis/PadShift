using PadShift.Lab.Storage;

namespace PadShift.Lab.Tests.Storage;

public sealed class DataFolderTests : IDisposable {
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("padshift-");

    private string New => Path.Combine(_root.FullName, "new");
    private string Old => Path.Combine(_root.FullName, "old");

    public void Dispose() {
        _root.Delete(true);
    }

    [Fact]
    public void TheOldFolderIsCopiedOnceAndKept() {
        Directory.CreateDirectory(Path.Combine(Old, "scripts"));
        File.WriteAllText(Path.Combine(Old, "scripts", "a.cmd"), "first");
        // Left by a copy that was interrupted.
        Directory.CreateDirectory(New + ".part");
        File.WriteAllText(Path.Combine(New + ".part", "half"), "");
        Assert.Equal(New, DataFolder.Choose(New, Old));
        Assert.Equal("first", File.ReadAllText(Path.Combine(New, "scripts", "a.cmd")));
        Assert.False(File.Exists(Path.Combine(New, "half")));
        File.WriteAllText(Path.Combine(Old, "scripts", "a.cmd"), "later");
        Assert.Equal(New, DataFolder.Choose(New, Old));
        Assert.Equal("first", File.ReadAllText(Path.Combine(New, "scripts", "a.cmd")));
    }

    [Fact]
    public void WithoutAnOldFolderTheNewOneIsUsedAndWithoutACopyTheOldOne() {
        Assert.Equal(New, DataFolder.Choose(New, Old));
        Directory.CreateDirectory(Old);
        using var locked = new FileStream(
            Path.Combine(Old, "locked"), FileMode.Create, FileAccess.ReadWrite, FileShare.None
        );
        Assert.Equal(Old, DataFolder.Choose(New, Old));
        Assert.False(Directory.Exists(New));
    }
}
