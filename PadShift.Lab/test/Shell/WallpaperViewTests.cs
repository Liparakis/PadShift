using Avalonia;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Tests.Shell;

public sealed class WallpaperViewTests {
    [Fact]
    public void APictureCoversTheDisplayAndStaysCentered() {
        Assert.Equal(
            new Rect(0, -60, 1920, 1200), WallpaperView.PlaceOf(new Size(256, 160), new Size(1920, 1080), false)
        );
        Assert.Equal(new Rect(0, 0, 1920, 1080), WallpaperView.PlaceOf(new Size(256, 160), new Size(1920, 1080), true));
    }

    [Fact]
    public void ABlurKeepsPlainColorsAndSpreadsADot() {
        var plain = Enumerable.Repeat((byte) 200, 40).ToArray();
        WallpaperView.BlurLine(plain, 0, 4, 10, 3);
        Assert.All(plain, value => Assert.Equal(200, value));
        var dot = new byte[40];
        dot[20] = 210;
        WallpaperView.BlurLine(dot, 0, 4, 10, 1);
        Assert.Equal((70, 70, 70, 0), (dot[16], dot[20], dot[24], dot[28]));
    }
}
