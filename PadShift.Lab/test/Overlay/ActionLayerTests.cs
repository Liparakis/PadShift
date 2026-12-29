using PadShift.Core.Geometry;
using PadShift.Core.Session;
using PadShift.Core.Windowing;
using PadShift.Lab.Overlay;

namespace PadShift.Lab.Tests.Overlay;

public class ActionLayerTests {
    private static readonly PixelRect Box = new(0, 0, 2560, 1440);
    private static readonly LabView Landing = new() { WindowOutline = Box };

    [Fact]
    public void ThePartsGoAroundTheOutlineWithoutOverlapping() {
        var parts = Enum.GetValues<OverlayPart>().Select(p => ActionLayer.AreaOf(p, Landing, 1))
                        .Where(a => !a.IsEmpty).ToArray();
        Assert.Equal(4, parts.Length);
        foreach (var a in parts) Assert.All(parts.Where(b => b != a), b => Assert.True(a.Intersect(b).IsEmpty));
        // Its whole line, and far less than the whole display.
        Assert.Equal(20 * 2 * (2572 + 1412), parts.Sum(a => a.Area));
    }

    [Fact]
    public void OnlyThePlaceWhereAWindowWillLandIsFilled() {
        Assert.Equal(new PixelRect(3, 3, 2557, 1437), ActionLayer.LandingOf(Landing, 1));
        Assert.True(ActionLayer.LandingOf(Landing with { WindowEdges = WindowEdges.Left }, 1).IsEmpty);
        Assert.True(ActionLayer.LandingOf(Landing with { CloseProgress = 0.5 }, 1).IsEmpty);
        Assert.True(ActionLayer.LandingOf(new LabView(), 1).IsEmpty);
        Assert.False(ActionLayer.AreaOf(OverlayPart.Middle, Landing with { CloseProgress = 0.5 }, 1).IsEmpty);
    }
}
