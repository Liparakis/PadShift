using PadShift.Core.Actions;
using PadShift.Lab.Actions;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Sharing;
using PadShift.Lab.Storage;
using PadShift.Lab.Studio;

namespace PadShift.Lab.Tests.Sharing;

public sealed class SharedUpdateTests : IDisposable {
    private readonly List<string> _problems = [];
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("padshift-update-");

    public void Dispose() {
        _root.Delete(true);
    }

    private Home Open(string name) {
        var root = _root.CreateSubdirectory(name).FullName;
        var folder = new LabFolder(root);
        return new Home(
            new LayoutShelf(root, _problems), new SkinShelf(folder, _problems), new UserActions(folder, _problems),
            new DesignShelf(root, _problems)
        );
    }

    // An empty page with a block and a button, by Ada.
    private static Home Draw(Home home) {
        var save = home.Actions.Add("Save", ActionKind.Keys, "ctrl+s")!;
        var block = home.Drawn.New("Block", 200, 100) with {
            Elements = [new Element("a", ElementKind.Box, 0, 0, 50, 50, Action: save.Id)]
        };
        home.Drawn.Keep(block);
        var button = new OwnButton(OwnButton.NewId(), save.Id);
        home.Pages.Keep(button);
        var page = home.Pages.Add(
            "Couch", Layout.Blank.Id,
            new Dictionary<string, Place> { [block.Id] = new(30, 40), [button.Id] = new(300, 40) }
        );
        home.Drawn.Keep(home.Drawn.OfPage(page));
        home.Pages.Use(page);
        home.Pages.Author = "Ada";
        return home;
    }

    // As pressing "Save file" does it.
    private static SharedLook Send(Home home) {
        var look = home.Sharer.Collect(home.Skins.All[0], out _);
        home.Pages.CountEdition(home.Pages.Current, look.Id);
        home.Pages.Save(home.Pages.Current, home.Pages.ChangesOf(home.Pages.Current));
        return SharedLookFormat.Read(SharedLookFormat.Write(look));
    }

    [Fact]
    public void ALaterEditionTakesThePlaceOfTheOneBefore() {
        var (mine, theirs) = (Draw(Open("mine")), Open("theirs"));
        var first = Send(mine);
        Assert.Null(theirs.Pages.AddedAs(first.Id));
        var (old, _) = theirs.Sharer.Add(first, true);
        theirs.Pages.Rename(old, "Sofa");
        theirs.Pages.Give("spotify", old);

        // Also after both were closed in between.
        var second = Send(Open("mine"));
        var later = Saved(theirs, "theirs");
        Assert.Equal((first.Id, 2), (second.Id, second.Edition));
        var earlier = later.Pages.AddedAs(second.Id)!;
        Assert.Equal(1, later.Pages.ArrivalOf(earlier)!.Edition);
        var (page, _) = later.Sharer.Add(second, true, earlier);

        Assert.Equal(("Sofa", page.Id), (page.Name(), later.Pages.PageFor("spotify").Id));
        Assert.Equal(2, later.Pages.ArrivalOf(page)!.Edition);
        Assert.Single(later.Pages.Layouts, l => l.IsOwn);
        Assert.Single(later.Pages.Buttons);
        Assert.Equal(2, later.Drawn.All.Count);
        Assert.Equal(later.Skins.BuiltIn.Count + 1, later.Skins.All.Count);
        Assert.Single(later.Actions.All);
        Assert.Empty(_problems);
    }

    [Fact]
    public void WhatAnotherPageShowsStays() {
        var (mine, theirs) = (Draw(Open("mine")), Open("theirs"));
        var (old, _) = theirs.Sharer.Add(Send(mine), true);
        var copy = theirs.Pages.Copy(old, "Copy");

        theirs.Sharer.Add(Send(mine), true, old);
        Assert.All(theirs.Pages.ChangesOf(copy).Keys, id =>
            Assert.True(theirs.Pages.Buttons.Any(b => b.Id == id) || theirs.Drawn.Find(id) is not null)
        );
        Assert.Contains(theirs.Skins.All, s => s.Id == theirs.Pages.SkinOf(copy));
    }

    [Fact]
    public void WhatTheUserHasStaysWhenAnUpdateFails() {
        var (mine, theirs) = (Draw(Open("mine")), Open("theirs"));
        var (old, _) = theirs.Sharer.Add(Send(mine), true);
        var next = Send(mine);
        for (var i = theirs.Pages.Buttons.Count; i < OwnButton.Most; i++)
            theirs.Pages.Keep(new OwnButton(OwnButton.NewId(), "padshift:copy"));
        Assert.Throws<IOException>(() => theirs.Sharer.Add(next, true, old));
        Assert.Contains(theirs.Pages.Layouts, l => l.Id == old.Id);
        Assert.NotNull(theirs.Drawn.Find(DesignShelf.PageId(old)));
    }

    [Fact]
    public void WhoMadeItFirstIsNamedFromThenOn() {
        var (ada, bob, eve) = (Draw(Open("ada")), Open("bob"), Open("eve"));
        var first = Send(ada);
        Assert.Null(first.Maker);

        bob.Pages.Author = "Bob";
        bob.Pages.Use(bob.Sharer.Add(first, true).Page);
        var changed = Send(bob);
        Assert.Equal(("Bob", "Ada", 1), (changed.Author, changed.Maker, changed.Edition));
        // It is a page of its own now, so it never takes the place of Ada's.
        Assert.NotEqual(first.Id, changed.Id);

        var page = eve.Sharer.Add(changed, true).Page;
        eve.Pages.Use(eve.Pages.Copy(page, "Mine"));
        Assert.Equal("Ada", Send(eve).Maker);
        Assert.Null(eve.Pages.ArrivalOf(eve.Pages.Current));

        ada.Pages.Use(ada.Sharer.Add(changed, true).Page);
        Assert.Null(Send(ada).Maker);
    }

    private Home Saved(Home home, string name) {
        home.Pages.Save(home.Pages.Current, home.Pages.ChangesOf(home.Pages.Current));
        return Open(name);
    }

    private sealed record Home(LayoutShelf Pages, SkinShelf Skins, UserActions Actions, DesignShelf Drawn) {
        public LookSharer Sharer => new(Pages, Skins, Actions, Drawn);
    }
}
