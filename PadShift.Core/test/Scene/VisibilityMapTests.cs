using PadShift.Core.Geometry;
using PadShift.Core.Scene;

namespace PadShift.Core.Tests.Scene;

public class VisibilityMapTests {
    [Fact]
    public void FrontWindowHidesOnlyWhatItCovers() {
        var front = new PixelRect(50, 50, 150, 150);
        var back = new PixelRect(0, 0, 200, 200);
        var regions = VisibilityMap.Compute([front, back]);
        Assert.Equal(back.Area - front.Area, regions[1].Sum(r => r.Area));
        Assert.Null(VisibilityMap.VisiblePart(new PixelRect(60, 60, 100, 100), regions[1]));
        Assert.Equal(
            new PixelRect(0, 60, 50, 80), VisibilityMap.VisiblePart(new PixelRect(0, 60, 100, 80), regions[1])
        );
    }

    [Fact]
    public void VisiblePiecesNeverOverlap() {
        var random = new Random(7);
        var windows = Enumerable.Range(0, 12).Select(_ => {
                var (x, y) = (random.Next(400), random.Next(400));
                return new PixelRect(x, y, x + random.Next(20, 300), y + random.Next(20, 300));
            }
        ).ToList();
        var all = VisibilityMap.Compute(windows).SelectMany(r => r).ToList();
        for (var i = 0; i < all.Count; i++) {
            for (var j = i + 1; j < all.Count; j++) Assert.True(all[i].Intersect(all[j]).IsEmpty);
        }
    }
}
