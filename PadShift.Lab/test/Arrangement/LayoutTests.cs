using Avalonia;
using PadShift.Lab.Arrangement;

namespace PadShift.Lab.Tests.Arrangement;

public class LayoutTests {
    [Fact]
    public void ANewBlockIsOfferedOnAnOldPageButNotShownOnIt() {
        var added = new Block("padshift:block/later", _ => null!, new Size(100, 100));
        var pieces = Layout.Classic.Build([.. Block.All, added], _ => null!);
        Assert.Equal(Layout.Classic.Places.Select(p => p.Block), pieces.SkipLast(1).Select(p => p.Id));
        Assert.DoesNotContain(pieces.SkipLast(1), p => p.Home.IsHidden);
        Assert.Equal((added.Id, true), (pieces[^1].Id, pieces[^1].Home.IsHidden));
    }

    [Fact]
    public void EveryPageHasItsOwnIdAndOnlyBlocksThatExist() {
        Assert.Equal(Layout.All.Count, Layout.All.Select(l => l.Id).Distinct().Count());
        Assert.Equal(Block.All.Count, Block.All.Select(b => b.Id).Distinct().Count());
        foreach (var layout in Layout.All) {
            Assert.All(layout.Places, p => Assert.Contains(Block.All, b => b.Id == p.Block));
            // What the page cannot do without is on every page.
            Assert.All(Block.All.Where(b => !b.CanHide), b => Assert.Contains(layout.Places, p => p.Block == b.Id));
            Assert.Contains(layout.Places, p => p.Block == Block.Controller);
        }
    }
}
