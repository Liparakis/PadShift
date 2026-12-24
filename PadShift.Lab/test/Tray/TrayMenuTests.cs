using Avalonia;
using PadShift.Lab.Tray;

namespace PadShift.Lab.Tests.Tray;

public sealed class TrayMenuTests
{
    private const int Shade = 20;
    private static readonly PixelSize Size = new(300, 200);

    [Theory]
    [InlineData(1700, 1060)] // Taskbar at the bottom, icon near the right end.
    [InlineData(1919, 1079)]
    [InlineData(960, 5)] // At the top.
    [InlineData(3, 900)] // On the left.
    [InlineData(-900, 500)] // Another display.
    public void TheWholeMenuIsOnTheScreen(int x, int y)
    {
        var area = x < 0 ? new PixelRect(-1920, 0, 1920, 1040) : new PixelRect(0, 0, 1920, 1040);
        var place = TrayMenu.PlaceFor(new PixelPoint(x, y), Size, area, Shade);
        var panel = new PixelRect(place.X + Shade, place.Y + Shade, Size.Width - 2 * Shade, Size.Height - 2 * Shade);
        Assert.Equal(panel, panel.Intersect(area));
    }

    [Fact]
    public void ItOpensRightAboveTheClickedPlace()
    {
        var place = TrayMenu.PlaceFor(new PixelPoint(900, 700), Size, new PixelRect(0, 0, 1920, 1040), Shade);
        Assert.Equal(new PixelPoint(750, 520), place);
    }
}
