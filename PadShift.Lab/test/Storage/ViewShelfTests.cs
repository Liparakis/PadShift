using PadShift.Lab.Shell;
using PadShift.Lab.Storage;

namespace PadShift.Lab.Tests.Storage;

public sealed class ViewShelfTests : IDisposable {
    private readonly List<string> _problems = [];
    private readonly string _root = Directory.CreateTempSubdirectory("padshift-").FullName;
    private string PathOfFile => Path.Combine(_root, "view.json");

    public void Dispose() {
        Directory.Delete(_root, true);
    }

    [Fact]
    public void TheSizeIsKept() {
        var view = new ViewSize(165, 120, Density.Wide);
        new ViewShelf(_root, _problems).Keep(view);
        Assert.Equal(view, new ViewShelf(_root, _problems).View);
        Assert.Empty(_problems);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("""{ "version": 2, "interface": 100, "text": 100, "density": "normal" }""")]
    [InlineData("""{ "version": 1, "interface": 9000, "text": 100, "density": "normal" }""")]
    [InlineData("""{ "version": 1, "interface": 100, "text": 100, "density": "huge" }""")]
    public void ABrokenFileGivesTheUsualSizeAndIsReportedAndLeftAlone(string content) {
        File.WriteAllText(PathOfFile, content);
        Assert.Equal(ViewSize.Default, new ViewShelf(_root, _problems).View);
        Assert.Single(_problems);
        Assert.Equal(content, File.ReadAllText(PathOfFile));
    }
}
