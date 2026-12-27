using Avalonia;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Storage;

namespace PadShift.Lab.Tests.Storage;

public sealed class LayoutShelfTests : IDisposable {
    private readonly List<string> _problems = [];
    private readonly string _root = Directory.CreateTempSubdirectory("padshift-layouts-").FullName;

    private string File => Path.Combine(_root, "layout.json");

    public void Dispose() {
        Directory.Delete(_root, true);
    }

    [Fact]
    public void APageFromBeforeThereWereSeveralIsClassicNow() {
        // As beta 12 wrote it.
        const string old = """
                           { "version": 1, "pieces": { "pointer": { "x": 381, "y": 513, "scale": 1.2, "isHidden": true } } }
                           """;
        System.IO.File.WriteAllText(File, old);
        var shelf = Open();
        Assert.Equal(Layout.Classic, shelf.Current);
        Assert.Equal(new Place(381, 513, 1.2, true), shelf.ChangesOf(Layout.Classic)[Block.Pointer]);
        Assert.Equal(old, System.IO.File.ReadAllText(File));

        shelf.Save(Layout.Classic, shelf.ChangesOf(Layout.Classic));
        Assert.Equal(old, System.IO.File.ReadAllText(Path.Combine(_root, "layout.v1.json")));
        Assert.Equal(new Place(381, 513, 1.2, true), Open().ChangesOf(Layout.Classic)[Block.Pointer]);
        Assert.Empty(_problems);
    }

    [Fact]
    public void KeepsLayoutsAndBlocksItDoesNotKnow() {
        System.IO.File.WriteAllText(
            File, """
                  { "version": 2, "used": "padshift:layout/later", "layouts": {
                    "padshift:layout/later": { "pieces": { "padshift:block/later": { "x": 1, "y": 2 } } } } }
                  """
        );
        var shelf = Open();
        Assert.Equal(Layout.Classic, shelf.Current);
        Assert.Single(_problems);
        shelf.Save(Layout.Classic, new Dictionary<string, Place> { [Block.Movement] = new(3, 4) });
        var text = System.IO.File.ReadAllText(File);
        Assert.Contains("\"used\": \"padshift:layout/later\"", text);
        Assert.Contains("padshift:block/later", text);
    }

    [Theory]
    [InlineData("{ \"version\": 3, \"layouts\": {} }")]
    [InlineData("{ \"version\": 2, \"layouts\": { \"padshift:layout/classic\": null } }")]
    [InlineData("not a layout")]
    public void NeverReplacesAFileItCannotRead(string text) {
        System.IO.File.WriteAllText(File, text);
        Open().Save(Layout.Classic, new Dictionary<string, Place>());
        Assert.Equal(text, System.IO.File.ReadAllText(File));
        Assert.Single(_problems);
    }

    [Fact]
    public void OwnButtonsComeBackAsTheyWereOnEveryPage() {
        var button = new OwnButton("user:button/abc", "padshift:copy", "Copy it", 120, ButtonShape.Tile);
        var plain = new OwnButton("user:button/def", "user:action/gone");
        var shelf = Open();
        shelf.Keep(button with { Name = "Before" });
        shelf.Keep(plain);
        shelf.Keep(button);
        shelf.Save(Layout.Classic, new Dictionary<string, Place> { [button.Id] = new(3, 4) });
        shelf.Save(Layout.New, new Dictionary<string, Place> { [button.Id] = new(5, 6) });
        var again = Open();
        Assert.Equal([button, plain], again.Buttons);
        Assert.Equal(new Place(5, 6), again.ChangesOf(Layout.New)[button.Id]);

        again.Remove(button);
        again.Save(Layout.New, new Dictionary<string, Place>());
        Assert.Equal([plain], Open().Buttons);
        Assert.DoesNotContain(button.Id, System.IO.File.ReadAllText(File));
        Assert.Empty(_problems);
    }

    [Theory]
    [InlineData("""{ "id": "padshift:block/controller", "action": "padshift:copy" }""")]
    [InlineData("""{ "id": "user:button/a" }""")]
    [InlineData("""{ "id": "user:button/a", "action": "padshift:copy", "color": 9999 }""")]
    [InlineData("""{ "id": "user:button/a", "action": "padshift:copy", "shape": "later" }""")]
    [InlineData("""{ "id": "user:button/a", "action": "a" }, { "id": "user:button/a", "action": "b" }""")]
    [InlineData("null")]
    public void AFileWithABrokenButtonIsKeptAsItIs(string buttons) {
        var text = $$"""{ "version": 2, "layouts": {}, "buttons": [{{buttons}}] }""";
        System.IO.File.WriteAllText(File, text);
        var shelf = Open();
        Assert.Empty(shelf.Buttons);
        shelf.Save(Layout.Classic, new Dictionary<string, Place>());
        Assert.Equal(text, System.IO.File.ReadAllText(File));
        Assert.Single(_problems);
    }

    private LayoutShelf Open() {
        return new LayoutShelf(_root, _problems);
    }
}
