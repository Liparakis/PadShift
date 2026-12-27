using Avalonia;
using PadShift.Lab.Arrangement;

namespace PadShift.Lab.Tests.Arrangement;

public class DeskLayoutTests {
    private static readonly Piece Widget = Make("a", true);
    private static readonly Piece Fixed = Make("b", false);

    private static Piece Make(string id, bool canHide) {
        return new Piece(
            new Block(id, _ => null!, new Size(200, 100), Kind: canHide ? BlockKind.Widget : BlockKind.Menu), null!, new Place(40, 40)
        );
    }

    [Fact]
    public void NothingCanBeLostOffTheSheet() {
        var layout = new DeskLayout(
            new Dictionary<string, Place> { ["a"] = new(99999, -99999, 50), ["b"] = new(0, 0, 1, true) }
        );
        Assert.True(new Rect(DeskLayout.Sheet).Inflate(0.01).Contains(layout.BoundsOf(Widget).Center));
        Assert.InRange(layout.Of(Widget).Scale, 0.5, 1.6);
        Assert.False(layout.Of(Fixed).IsHidden);
    }

    [Fact]
    public void KeepsOnlyChangesAndUnknownWidgets() {
        var layout = new DeskLayout(new Dictionary<string, Place> { ["newer"] = new(1, 2) });
        Assert.Equal(Widget.Home, layout.Of(Widget));
        layout.Put(Widget, new Place(100, 200, 1.2, true));
        Assert.Equal(new Place(100, 200, 1.2, true), layout.Of(Widget));
        layout.Reset(Widget);
        Assert.Equal(Widget.Home, layout.Of(Widget));
        Assert.Equal(["newer"], layout.Changed.Keys);
    }

    [Fact]
    public void LinesUpOnlyWithWhatIsNear() {
        Rect[] others = [new(400, 300, 100, 100)];
        Assert.Equal((new Point(400, 200), 400.0, 300.0), DeskLayout.Snap(new Rect(404, 197, 200, 100), others));
        Assert.Equal((new Point(130, 130), null, null), DeskLayout.Snap(new Rect(130, 130, 203, 47), others));
    }

    [Fact]
    public void SomethingNewGoesWhereNothingIs() {
        var size = new Size(220, 50);
        var taken = new List<Rect>();
        for (var i = 0; i < 6; i++) {
            var place = new Rect(DeskLayout.FreePlace(size, taken), size);
            Assert.DoesNotContain(taken, t => t.Intersects(place));
            Assert.True(new Rect(DeskLayout.Sheet).Contains(place));
            taken.Add(place);
        }
    }
}
