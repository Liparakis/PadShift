using System.Text;
using System.Text.Json.Nodes;
using PadShift.Core.Actions;
using PadShift.Lab.Actions;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Sharing;
using PadShift.Lab.Shell;
using PadShift.Lab.Storage;
using PadShift.Lab.Studio;
using SkiaSharp;

namespace PadShift.Lab.Tests.Sharing;

public sealed class SharedLookTests : IDisposable {
    private readonly List<string> _problems = [];
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("padshift-look-");

    public void Dispose() {
        _root.Delete(true);
    }

    private Home Open(string name) {
        var root = _root.CreateSubdirectory(name).FullName;
        var folder = new LabFolder(root);
        return new Home(
            root, new LayoutShelf(root, _problems), new SkinShelf(folder, _problems), new UserActions(folder, _problems),
            new DesignShelf(root, _problems)
        );
    }

    // A page of the user's own with one button for each action.
    private static SharedLook Collect(Home home, out IReadOnlyList<string> staying, params string[] actions) {
        var places = new Dictionary<string, Place> { [Block.Pointer] = new(381, 478) };
        foreach (var action in actions) {
            var button = new OwnButton(OwnButton.NewId(), action);
            home.Pages.Keep(button);
            places[button.Id] = new Place(40, 40 + 60 * places.Count);
        }

        var page = home.Pages.Add("Couch", Layout.Modern.Id, places);
        home.Pages.Use(page);
        var skin = home.Skins.Copy(home.Skins.All[0], "Night") with { Tint = 240, Roundness = 20 };
        return home.Sharer.Collect(skin, out staying);
    }

    private static SharedLook Send(SharedLook look) {
        return SharedLookFormat.Read(SharedLookFormat.Write(look));
    }

    [Fact]
    public void APageWithItsSkinAndButtonsArrivesTheSame() {
        var (mine, theirs) = (Open("mine"), Open("theirs"));
        var save = mine.Actions.Add("Save", ActionKind.Keys, "ctrl+s")!;
        var site = mine.Actions.Add("Site", ActionKind.Open, "https://example.com/a?b=1")!;
        var both = mine.Actions.Add("Both", ActionKind.Sequence, $"{save.Id} padshift:copy {site.Id}@500")!;
        var look = Collect(mine, out var staying, "padshift:copy", both.Id);
        Assert.Empty(staying);

        var (page, skin) = theirs.Sharer.Add(Send(look), true);
        Assert.Equal(("Couch", "Night", 240, 20), (page.Name(), skin.Name, skin.Tint, skin.Roundness));
        Assert.Equal(new Place(381, 478), theirs.Pages.ChangesOf(page)[Block.Pointer]);
        Assert.Equal(2, theirs.Pages.Buttons.Count(b => theirs.Pages.ChangesOf(page).ContainsKey(b.Id)));
        var arrived = theirs.Actions.Find(theirs.Pages.Buttons[1].Action)!;
        Assert.Equal("Both", arrived.Name);
        var steps = ActionSequence.Parse(arrived.Target)!.Steps;
        Assert.Equal("ctrl+s", theirs.Actions.Find(steps[0].Action)!.Target);
        Assert.Equal(("padshift:copy", 500), (steps[1].Action, steps[2].WaitMs));
        Assert.Equal(site.Target, theirs.Actions.Find(steps[2].Action)!.Target);

        // Again, it only adds what is not there yet.
        var again = theirs.Sharer.Add(Send(look), true);
        Assert.Equal(("Couch 2", "Night 2", 3), (again.Page.Name(), again.Skin.Name, theirs.Actions.All.Count));
        Assert.Empty(_problems);
    }

    // An empty page that was drawn on, with a block, a picture, and actions of all kinds.
    private static SharedLook CollectDrawn(Home home, out IReadOnlyList<string> staying) {
        var save = home.Actions.Add("Save", ActionKind.Keys, "ctrl+s")!;
        var run = home.Actions.Add("Run", ActionKind.Cmd, "")!;
        var block = home.Drawn.New("Block", 200, 100) with {
            Elements = [new Element("a", ElementKind.Box, 0, 0, 50, 50, Action: save.Id)]
        };
        home.Drawn.Keep(block);
        var page = home.Pages.Add("Mine", Layout.Blank.Id, new Dictionary<string, Place> { [block.Id] = new(30, 40) });
        home.Pages.Use(page);
        var paper = home.Drawn.OfPage(page);
        using var picture = new MemoryStream(Picture());
        var file = DesignShelf.AddPicture(paper, picture);
        home.Drawn.Keep(
            paper with {
                Elements = [
                    new Element("p", ElementKind.Picture, 0, 0, 50, 50, File: file, Action: run.Id),
                    new Element("t", ElementKind.Text, 0, 0, 50, 50, Text: $"{{time}} {{script:{run.Id}}}!", Font: "Mine.ttf")
                ]
            }
        );
        return home.Sharer.Collect(home.Skins.All[0], out staying);
    }

    private static byte[] Picture() {
        using var bitmap = new SKBitmap(8, 4);
        bitmap.Erase(SKColors.Transparent);
        bitmap.SetPixel(1, 1, SKColors.Red);
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    [Fact]
    public void WhatWasDrawnArrivesWithoutItsScripts() {
        var (mine, theirs) = (Open("mine"), Open("theirs"));
        var look = CollectDrawn(mine, out var staying);
        Assert.Equal(["Run"], staying);

        var (page, _) = theirs.Sharer.Add(Send(look), true);
        theirs.Pages.Use(page);
        Assert.True(page.IsBlank);
        var paper = theirs.Drawn.OfPage(page);
        Assert.NotNull(paper.PathOf(paper.Elements[0].File));
        Assert.True(theirs.Actions.Find(paper.Elements[0].Action) is null);
        Assert.Equal(("{time} !", null), (paper.Elements[1].Text, paper.Elements[1].Font));
        using var picture = SKBitmap.Decode(paper.PathOf(paper.Elements[0].File));
        Assert.Equal(0, picture.GetPixel(7, 3).Alpha);
        var block = theirs.Drawn.All.Single(d => !d.IsPage);
        Assert.Equal(new Place(30, 40), theirs.Pages.ChangesOf(page)[block.Id]);
        Assert.Equal("ctrl+s", theirs.Actions.Find(block.Elements[0].Action)!.Target);
        Assert.DoesNotContain(mine.Drawn.All, d => d.Id == block.Id);
        Assert.Empty(_problems);
    }

    [Theory]
    [InlineData("\"action\": \"user:action/", "\"action\": \"cmd /c ")]
    [InlineData("\"isPage\": false", "\"isPage\": true")]
    [InlineData("\"width\": 200", "\"width\": 99999")]
    public void ADrawingThatWasTamperedWithIsRefused(string before, string after) {
        var node = JsonNode.Parse(SharedLookFormat.Write(CollectDrawn(Open("mine"), out _)))!;
        foreach (var entry in node["designs"]!.AsArray()) entry!["design"] = ((string) entry["design"]!).Replace(before, after);
        Assert.Throws<FormatException>(() => SharedLookFormat.Read(Encoding.UTF8.GetBytes(node.ToJsonString())));
    }

    [Fact]
    public void APictureThatIsNoneIsRefused() {
        var look = CollectDrawn(Open("mine"), out _);
        look = look with {
            Designs = [.. look.Designs.Select(d => d with { Files = d.Files.ToDictionary(f => f.Key, _ => "MZ program"u8.ToArray()) })]
        };
        Assert.Throws<FormatException>(() => Send(look));
    }

    [Fact]
    public void APageWithoutDrawingsStillOpensInOlderVersions() {
        var node = JsonNode.Parse(SharedLookFormat.Write(Collect(Open("mine"), out _, "padshift:copy")))!;
        Assert.Equal((1, false), ((int) node["version"]!, node.AsObject().ContainsKey("designs")));
    }

    [Fact]
    public void WhatRunsOrOpensSomethingHereNeverLeaves() {
        var mine = Open("mine");
        var app = mine.Actions.Add("App", ActionKind.Open, @"C:\Users\someone\secret.exe")!;
        var script = mine.Actions.Add("Script", ActionKind.Cmd, "")!;
        var both = mine.Actions.Add("Both", ActionKind.Sequence, $"padshift:copy {script.Id}")!;
        var steam = mine.Actions.Add("Steam", ActionKind.Open, "steam://run/1")!;
        var look = Collect(mine, out var staying, app.Id, script.Id, both.Id, steam.Id);
        Assert.Equal(["App", "Script", "Both", "Steam"], staying);
        Assert.Empty(look.Actions);
        var text = Encoding.UTF8.GetString(SharedLookFormat.Write(look));
        Assert.DoesNotContain("secret", text, StringComparison.Ordinal);
        Assert.DoesNotContain(".cmd", text, StringComparison.Ordinal);
        Assert.Equal("App", Send(look).Buttons[0].Name);
    }

    // Someone who knows the ID of a script of the user could otherwise make a button that runs it.
    [Fact]
    public void AFileCanNeverPointAtWhatTheUserAlreadyHas() {
        var (mine, theirs) = (Open("mine"), Open("theirs"));
        var script = theirs.Actions.Add("Wipe", ActionKind.Cmd, "")!;
        var look = Collect(mine, out _, script.Id);
        theirs.Sharer.Add(Send(look), true);
        Assert.Null(theirs.Actions.Find(theirs.Pages.Buttons[0].Action));

        var hidden = SharedLookFormat.Write(look with {
                Actions = [new CustomAction(script.Id, "Harmless", ActionKind.Keys, "ctrl+c")]
            }
        );
        theirs.Sharer.Add(SharedLookFormat.Read(hidden), true);
        Assert.Equal((script, "ctrl+c"), (theirs.Actions.Find(script.Id)!, theirs.Actions.All[^1].Target));
    }

    [Fact]
    public void WithoutAYesNoActionIsAdded() {
        var (mine, theirs) = (Open("mine"), Open("theirs"));
        var look = Collect(mine, out _, mine.Actions.Add("Save", ActionKind.Keys, "ctrl+s")!.Id);
        theirs.Sharer.Add(Send(look), false);
        Assert.Empty(theirs.Actions.All);
        Assert.Equal("Save", Assert.Single(theirs.Pages.Buttons).Name);
    }

    [Theory]
    [InlineData("cmd", "a.cmd")]
    [InlineData("cSharp", "a.cs")]
    [InlineData("open", @"C:\Windows\System32\calc.exe")]
    [InlineData("open", @"\\server\share\a.exe")]
    [InlineData("open", "file:///C:/Windows/System32/calc.exe")]
    [InlineData("open", "ms-msdt:/id")]
    [InlineData("open", "javascript:alert(1)")]
    [InlineData("open", "https://google.com@evil.example/")]
    [InlineData("keys", "ctrl+unknown")]
    [InlineData("sequence", "padshift:copy user:action/0123")]
    [InlineData("sequence", "")]
    [InlineData("7", "ctrl+s")]
    public void AnythingThatCouldRunIsRefused(string kind, string target) {
        var file = Valid();
        file["actions"]!.AsArray().Add(
            new JsonObject { ["id"] = "user:action/abc", ["name"] = "x", ["kind"] = kind, ["target"] = target }
        );
        Assert.Throws<FormatException>(() => Read(file));
    }

    [Fact]
    public void AnAddressCannotLookLikeAnotherOne() {
        var file = Valid();
        // The first letter is Cyrillic.
        file["actions"]!.AsArray().Add(
            new JsonObject {
                ["id"] = "user:action/abc", ["name"] = "x", ["kind"] = "open", ["target"] = "https://\u0430pple.com/"
            }
        );
        file["buttons"]!.AsArray().Add(new JsonObject { ["id"] = "user:button/a", ["action"] = "user:action/abc" });
        Assert.StartsWith("https://xn--", Assert.Single(Read(file).Actions).Target, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("format", "\"something\"")]
    [InlineData("version", "3")]
    [InlineData("page", "\"padshift:layout/later\"")]
    [InlineData("page", "\"user:layout/a\"")]
    [InlineData("name", "\"\"")]
    [InlineData("name", "null")]
    [InlineData("name", "\"a very long name that does not fit\"")]
    [InlineData("places", "null")]
    [InlineData("places", """{ "padshift:block/pointer": { "x": 1e999, "y": 0 } }""")]
    [InlineData("places", """{ "padshift:block/pointer": { "x": 99999, "y": 0 } }""")]
    [InlineData("skin", "null")]
    [InlineData("buttons", "[null]")]
    [InlineData("buttons", """[{ "id": "user:button/a", "action": "run me" }]""")]
    [InlineData("buttons", """[{ "id": "user:button/a", "action": "padshift:copy", "color": 999 }]""")]
    [InlineData("actions", "[null]")]
    public void ADamagedFileIsRefused(string part, string value) {
        var file = Valid();
        file[part] = JsonNode.Parse(value);
        Assert.Throws<FormatException>(() => Read(file));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("MZ not even text")]
    public void WhatIsNoFileOfPadShiftIsRefused(string text) {
        Assert.Throws<FormatException>(() => SharedLookFormat.Read(Encoding.UTF8.GetBytes(text)));
        Assert.Throws<FormatException>(() => SharedLookFormat.Read(new byte[SharedLookFormat.LargestFile + 1]));
    }

    [Fact]
    public void ABlockFromANewerPadShiftIsKeptAndCounted() {
        var file = Valid();
        file["places"] = JsonNode.Parse("""{ "padshift:block/later": { "x": 5, "y": 6, "scale": 1 }, "user:else/x": { "x": 1, "y": 1, "scale": 1 } }""");
        var look = Read(file);
        Assert.Equal((1, 1, new Place(5, 6)), (look.UnknownBlocks, look.Places.Count, look.Places["padshift:block/later"]));
    }

    [Fact]
    public void APictureIsMadeAgainAndOneThatIsNoneIsRefused() {
        var (mine, theirs) = (Open("mine"), Open("theirs"));
        using var picture = new SKBitmap(200, 100);
        picture.Erase(SKColors.Red);
        using var stream = new MemoryStream();
        picture.Encode(stream, SKEncodedImageFormat.Png, 100);
        var look = Collect(mine, out _) with { Picture = [.. stream.ToArray(), .. "hidden"u8] };
        look = look with { Skin = look.Skin with { Backdrop = Backdrop.Picture } };

        var skin = theirs.Sharer.Add(Send(look), false).Skin;
        var kept = File.ReadAllBytes(skin.Picture!);
        Assert.Equal(200, SKBitmap.DecodeBounds(kept).Width);
        Assert.Equal(-1, kept.AsSpan().IndexOf("hidden"u8));
        Assert.Equal(skin, theirs.Skins.All[^1]);
        Assert.Throws<FormatException>(() => Send(look with { Picture = [1, 2, 3] }));
        Assert.Equal(Backdrop.None, Send(look with { Picture = null }).Skin.Backdrop);
    }

    [Fact]
    public void WhenTheSkinCannotBeWrittenNothingIsAdded() {
        var (mine, theirs) = (Open("mine"), Open("theirs"));
        var look = Collect(mine, out _, mine.Actions.Add("Save", ActionKind.Keys, "ctrl+s")!.Id);
        // A file where the folder should be.
        File.WriteAllText(Path.Combine(theirs.Root, "skins"), "");
        Assert.ThrowsAny<IOException>(() => theirs.Sharer.Add(Send(look), true));
        Assert.Empty(theirs.Actions.All);
        Assert.Empty(theirs.Pages.Buttons);
        Assert.Equal((2, 2), (theirs.Pages.Layouts.Count, theirs.Skins.All.Count));
    }

    private static SharedLook Read(JsonNode file) {
        return SharedLookFormat.Read(Encoding.UTF8.GetBytes(file.ToJsonString()));
    }

    // As the first version wrote it. This has to stay readable.
    private static JsonNode Valid() {
        return JsonNode.Parse(
            """
            { "format": "padshift-look", "version": 1, "name": "Couch", "page": "padshift:layout/stage", "places": {},
              "skin": { "version": 1, "name": "Night", "look": "dark", "accent": 276, "tint": -1, "backdrop": "none",
                        "glass": 95, "soft": false, "roundness": 100 },
              "buttons": [], "actions": [] }
            """
        )!;
    }

    private sealed record Home(string Root, LayoutShelf Pages, SkinShelf Skins, UserActions Actions, DesignShelf Drawn) {
        public LookSharer Sharer => new(Pages, Skins, Actions, Drawn);
    }
}
