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
    public void AFileFromBeforeThereWereSeveralPagesIsKeptWithWhatWasInIt() {
        // As beta 12 wrote it.
        const string old = """
                           { "version": 1, "pieces": { "pointer": { "x": 381, "y": 513, "scale": 1.2, "isHidden": true } } }
                           """;
        System.IO.File.WriteAllText(File, old);
        var shelf = Open();
        Assert.Equal(Layout.Default, shelf.Current);
        Assert.Equal(old, System.IO.File.ReadAllText(File));

        shelf.Save(shelf.Current, shelf.ChangesOf(shelf.Current));
        Assert.Equal(old, System.IO.File.ReadAllText(Path.Combine(_root, "layout.v1.json")));
        Assert.Contains("1.2", System.IO.File.ReadAllText(File));
        Assert.Empty(_problems);
    }

    [Fact]
    public void WhatWasMadeFromClassicIsMadeFromTheDefaultPageNow() {
        // As beta 24 wrote it.
        const string old = """
                           { "version": 2, "used": "padshift:layout/classic", "layouts": {
                             "padshift:layout/classic": { "pieces": { "padshift:block/pointer": { "x": 1, "y": 2, "scale": 1 } } },
                             "user:layout/a": { "name": "Couch", "base": "padshift:layout/classic", "pieces": {
                               "padshift:block/profiles": { "x": 3, "y": 4, "scale": 1, "isHidden": true },
                               "user:button/b": { "x": 5, "y": 6, "scale": 1 } } } },
                             "apps": { "spotify": "padshift:layout/classic", "vlc": "user:layout/a" } }
                           """;
        System.IO.File.WriteAllText(File, old);
        var shelf = Open();
        Assert.Equal(Layout.Default, shelf.Current);
        Assert.Equal(Layout.Default, shelf.PageFor("spotify"));
        var own = shelf.PageFor("vlc");
        Assert.Equal(("Couch", Layout.Default.Id), (own.Name(), shelf.OriginOf(own)));
        Assert.Equal(Layout.Default.Places, own.Places);
        var places = shelf.ChangesOf(own);
        Assert.Equal(new Place(5, 6), places["user:button/b"]);
        // Two of the three widgets were seen on it, without being in the file.
        Assert.False(places[Block.Movement].IsHidden);
        Assert.False(places[Block.Pointer].IsHidden);
        Assert.True(places[Block.Profiles].IsHidden);
        Assert.Equal(old, System.IO.File.ReadAllText(File));

        shelf.Save(own, places);
        Assert.Equal(old, System.IO.File.ReadAllText(Path.Combine(_root, "layout.classic.json")));
        var again = Open();
        Assert.Equal(places, again.ChangesOf(again.PageFor("vlc")));
        again.Save(own, places);
        Assert.Equal(old, System.IO.File.ReadAllText(Path.Combine(_root, "layout.classic.json")));
        Assert.Empty(_problems);
    }

    [Fact]
    public void AnAppGetsItsOwnPageThenTheOneOfItsKindThenTheUsualOne() {
        var shelf = Open();
        var music = shelf.Add("Music", Layout.Blank.Id, new Dictionary<string, Place>());
        var media = shelf.Add("Media", Layout.Default.Id, new Dictionary<string, Place>());
        shelf.Give("spotify", music);
        shelf.Give("category:media", media);
        shelf.Save(Layout.Default, shelf.ChangesOf(Layout.Default));

        shelf = Open();
        Assert.Equal(music.Id, shelf.PageFor("spotify").Id);
        Assert.Equal(media.Id, shelf.PageFor("vlc").Id);
        Assert.Equal(Layout.Default, shelf.PageFor("notepad"));

        shelf.Remove(shelf.PageFor("spotify"));
        Assert.Equal(media.Id, shelf.PageFor("spotify").Id);
        shelf.Give("category:media", null);
        Assert.Equal(Layout.Default, shelf.PageFor("spotify"));
        Assert.Empty(_problems);
    }

    [Fact]
    public void APageThatIsOnlyShownForAnAppIsNotTheUsualOneAfterwards() {
        var shelf = Open();
        var own = shelf.Copy(Layout.Default, "Music");
        shelf.Use(own);
        shelf.Usual = Layout.Default.Id;
        shelf.Save(own, shelf.ChangesOf(own));

        Assert.Equal(own, shelf.Current);
        Assert.Equal(Layout.Default, Open().Current);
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
        Assert.Equal(Layout.Default, shelf.Current);
        Assert.Single(_problems);
        shelf.Save(Layout.Default, new Dictionary<string, Place> { [Block.Movement] = new(3, 4) });
        var text = System.IO.File.ReadAllText(File);
        Assert.Contains("\"used\": \"padshift:layout/later\"", text);
        Assert.Contains("padshift:block/later", text);
    }

    [Theory]
    [InlineData("{ \"version\": 3, \"layouts\": {} }")]
    [InlineData("{ \"version\": 2, \"layouts\": { \"padshift:layout/stage\": null } }")]
    [InlineData("not a layout")]
    public void NeverReplacesAFileItCannotRead(string text) {
        System.IO.File.WriteAllText(File, text);
        Open().Save(Layout.Default, new Dictionary<string, Place>());
        Assert.Equal(text, System.IO.File.ReadAllText(File));
        Assert.Single(_problems);
    }

    [Fact]
    public void AnOwnPageIsACopyThatGoesItsOwnWay() {
        var shelf = Open();
        shelf.Save(Layout.Default, new Dictionary<string, Place> { [Block.Pointer] = new(3, 4) });
        var own = shelf.Copy(shelf.Copy(Layout.Default, "First"), "Second");
        shelf.Use(own);
        shelf.Save(own, new Dictionary<string, Place> { [Block.Pointer] = new(5, 6) });
        shelf.Rename(own, "Couch");
        shelf.Save(shelf.Current, shelf.ChangesOf(own));

        var again = Open();
        Assert.Equal((own.Id, "Couch"), (again.Current.Id, again.Current.Name()));
        Assert.Equal(Layout.Default.Places, again.Current.Places);
        Assert.Equal(new Place(5, 6), again.ChangesOf(again.Current)[Block.Pointer]);
        Assert.Equal(new Place(3, 4), again.ChangesOf(Layout.Default)[Block.Pointer]);
        Assert.Equal(3, again.Layouts.Count);

        again.Remove(again.Current);
        Assert.Equal(Layout.Default, again.Current);
        Assert.Empty(_problems);
    }

    [Fact]
    public void APageMadeFromALaterOneIsKeptButNotOffered() {
        System.IO.File.WriteAllText(
            File, """{ "version": 2, "layouts": { "user:layout/a": { "name": "Mine", "base": "padshift:layout/later" } } }"""
        );
        var shelf = Open();
        Assert.Equal(Layout.All, shelf.Layouts);
        shelf.Save(Layout.Default, new Dictionary<string, Place>());
        Assert.Contains("padshift:layout/later", System.IO.File.ReadAllText(File));
    }

    [Fact]
    public void OwnButtonsComeBackAsTheyWereOnEveryPage() {
        var button = new OwnButton("user:button/abc", "padshift:copy", "Copy it", 120, ButtonShape.Tile);
        var plain = new OwnButton("user:button/def", "user:action/gone");
        var shelf = Open();
        shelf.Keep(button with { Name = "Before" });
        shelf.Keep(plain);
        shelf.Keep(button);
        var own = shelf.Add("Mine", Layout.Default.Id, new Dictionary<string, Place> { [button.Id] = new(3, 4) });
        shelf.Save(Layout.Default, new Dictionary<string, Place> { [button.Id] = new(5, 6) });
        var again = Open();
        Assert.Equal([button, plain], again.Buttons);
        Assert.Equal(new Place(3, 4), again.ChangesOf(own)[button.Id]);
        Assert.Equal(new Place(5, 6), again.ChangesOf(Layout.Default)[button.Id]);

        again.Remove(button);
        again.Save(Layout.Default, new Dictionary<string, Place>());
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
        shelf.Save(Layout.Default, new Dictionary<string, Place>());
        Assert.Equal(text, System.IO.File.ReadAllText(File));
        Assert.Single(_problems);
    }

    private LayoutShelf Open() {
        return new LayoutShelf(_root, _problems);
    }
}
