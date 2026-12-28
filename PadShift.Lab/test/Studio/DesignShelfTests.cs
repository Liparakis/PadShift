using System.Text.Json;
using PadShift.Lab.Studio;

namespace PadShift.Lab.Tests.Studio;

public sealed class DesignShelfTests : IDisposable {
    private readonly List<string> _problems = [];
    private readonly string _root = Directory.CreateTempSubdirectory("padshift-designs-").FullName;

    public void Dispose() {
        Directory.Delete(_root, true);
    }

    private static Element Text(string id = "text-1") {
        return new Element(id, ElementKind.Text, 0, 0, 100, 40, Text: "It is {time}", Opacity: 0);
    }

    private static string File1(string piece, int version = 1) {
        return $$"""
                 { "version": {{version}}, "name": "Mine", "isPage": false, "width": 300, "height": 200,
                   "elements": [ { "id": "a", "kind": "box", "x": 1, "y": 2, "width": 30, "height": 40, {{piece}} } ] }
                 """;
    }

    [Fact]
    public void EverythingAboutADesignIsKept() {
        using var shelf = new DesignShelf(_root, _problems);
        var design = shelf.New("Mine", 300, 200) with {
            Elements = [
                Text(), new Element(
                    "box-1", ElementKind.Box, 5, 6, 70, 80, 30, 50, Paint.Accent, "#80FF0000", 3, 12,
                    Follows: "LeftStick", Reach: -20, Button: "A", Action: "padshift:click",
                    Selected: new Change("#00FF00", Scale: 110), Pressed: new Change(Opacity: 0, Down: 4), Pace: 0, Shown: "!Paused", Group: "g",
                    Blend: "none", BlendTurn: 45, Shadow: "accent", ShadowSize: 0, ShadowDown: 5
                )
            ]
        };
        shelf.Keep(design);

        using var again = new DesignShelf(_root, _problems);
        Assert.Equal(design.Elements, again.All.Single().Elements);
        Assert.Equal((design.Id, "Mine", 300.0, 200.0), (again.All[0].Id, again.All[0].Name, again.All[0].Width, again.All[0].Height));
        Assert.Empty(_problems);
    }

    [Fact]
    public void AFileCanBeShortAndHoldNotes() {
        // As someone would write it by hand.
        var design = DesignFormat.Read(File1("\"color\": \"accent\", // mine\n"), "user:design/a", _root);
        Assert.Equal(new Element("a", ElementKind.Box, 1, 2, 30, 40, Color: "accent"), design.Elements.Single());
    }

    [Theory]
    [InlineData("\"color\": \"redd\"")]
    [InlineData("\"colour\": \"accent\"")]
    [InlineData("\"file\": \"..\\\\secret.png\"")]
    [InlineData("\"file\": \"C:/secret.png\"")]
    [InlineData("\"file\": \"nul.png\"")]
    [InlineData("\"value\": \"Password\"")]
    [InlineData("\"button\": \"3\"")]
    [InlineData("\"shown\": \"!!Magnet\"")]
    [InlineData("\"shown\": \"!\"")]
    [InlineData("\"blend\": \"redd\"")]
    [InlineData("\"shadowSize\": 5000")]
    [InlineData("\"opens\": \"Calculator\"")]
    [InlineData("\"setting\": \"pointer.nothing\"")]
    [InlineData("\"while\": \"Raining\"")]
    [InlineData("\"opacity\": 900")]
    [InlineData("\"kind\": 1")]
    [InlineData("\"selected\": { \"scale\": 9000 }")]
    [InlineData("\"turn\": 1e99")]
    public void AMistakeIsNamedAndNeverUsed(string piece) {
        Assert.Throws<JsonException>(() => DesignFormat.Read(File1(piece), "user:design/a", _root));
    }

    [Fact]
    public void ANewerFileIsRefused() {
        Assert.Throws<JsonException>(() => DesignFormat.Read(File1("\"wobble\": 1", 2), "user:design/a", _root));
    }

    [Fact]
    public void AMistakeMadeOutsideIsNeverWrittenOver() {
        using var shelf = new DesignShelf(_root, _problems);
        var design = shelf.New("Mine", 300, 200) with { Elements = [Text()] };
        shelf.Keep(design);
        var path = Path.Combine(design.Folder, DesignShelf.FileName);
        File.WriteAllText(path, "{ broken");
        shelf.Reload();
        shelf.Reload();

        Assert.Single(_problems);
        Assert.Equal(design.Elements, shelf.Find(design.Id)!.Elements);
        Assert.Throws<IOException>(() => shelf.Keep(design with { Name = "Other" }));
        Assert.Equal("{ broken", File.ReadAllText(path));
    }

    [Fact]
    public void AChangeFromOutsideIsSeen() {
        using var shelf = new DesignShelf(_root, _problems);
        var design = shelf.New("Mine", 300, 200);
        shelf.Keep(design);
        var changes = 0;
        shelf.Changed += () => changes++;
        shelf.Reload();
        Assert.Equal(0, changes);

        File.WriteAllText(Path.Combine(design.Folder, DesignShelf.FileName), DesignFormat.Write(design with { Name = "New" }));
        shelf.Reload();
        Assert.Equal((1, "New"), (changes, shelf.Find(design.Id)!.Name));

        Directory.Delete(design.Folder, true);
        shelf.Reload();
        Assert.Equal((2, 0), (changes, shelf.All.Count));
    }

    [Fact]
    public void ACopyHasItsOwnFiles() {
        using var shelf = new DesignShelf(_root, _problems);
        var design = shelf.New("Mine", 300, 200) with {
            Elements = [new Element("p", ElementKind.Picture, 0, 0, 10, 10, File: "a.png")]
        };
        shelf.Keep(design);
        File.WriteAllText(Path.Combine(design.Folder, "a.png"), "x");
        var copy = shelf.Copy(design, Design.Prefix + "copy", "Second");
        shelf.Remove(design);
        Assert.NotNull(copy.PathOf("a.png"));
        Assert.False(Directory.Exists(design.Folder));
    }

    [Fact]
    public void EveryButtonHasANameThatIsFoundAgain() {
        Assert.All(LiveValue.Buttons, b => Assert.Equal(b, LiveValue.ButtonOf(LiveValue.NameOf(b))));
        Assert.Null(LiveValue.ButtonOf("0"));
        Assert.Equal(LiveValue.Buttons.Count, LiveValue.Buttons.Select(LiveValue.NameOf).Distinct().Count());
    }

    [Fact]
    public void OnlyKnownNamesBecomeValues() {
        var text = new LiveText("{time} {what} { {script:user:action/1}{battery");
        Assert.Equal("12 {what} { ok{battery", text.Fill(n => n == "time" ? "12" : "ok"));
        Assert.Equal(["user:action/1"], text.Scripts);
        Assert.False(new LiveText("plain } {").IsLive);
    }
}
