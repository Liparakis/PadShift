using PadShift.Lab.Storage;
using SkiaSharp;

namespace PadShift.Lab.Tests.Storage;

public sealed class PictureShrinkerTests : IDisposable {
    private readonly string _root = Directory.CreateTempSubdirectory("padshift-pictures-").FullName;

    public void Dispose() {
        Directory.Delete(_root, true);
    }

    // Red on the left and blue on the right.
    private SKBitmap Shrink(SKEncodedImageFormat format, int width, int height, int most) {
        using var picture = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(picture)) {
            canvas.Clear(SKColors.Red);
            using var blue = new SKPaint();
            blue.Color = SKColors.Blue;
            canvas.DrawRect(width / 2f, 0, width / 2f, height, blue);
        }

        var (source, target) = (Path.Combine(_root, "source"), Path.Combine(_root, "target"));
        using (var file = File.Create(source)) picture.Encode(file, format, 95);
        PictureShrinker.Shrink(source, target, most);
        return SKBitmap.Decode(target);
    }

    [Theory]
    [InlineData(SKEncodedImageFormat.Png)]
    [InlineData(SKEncodedImageFormat.Jpeg)]
    [InlineData(SKEncodedImageFormat.Webp)]
    public void APictureGetsSmallerAndLooksTheSame(SKEncodedImageFormat format) {
        using var small = Shrink(format, 1000, 500, 300);
        Assert.Equal((300, 150), (small.Width, small.Height));
        var (left, right) = (small.GetPixel(60, 75), small.GetPixel(240, 75));
        Assert.True(left is { Red: > 230, Blue: < 25 } && right is { Red: < 25, Blue: > 230 }, $"{left} {right}");
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(255, false)]
    public void OnlyWhatCanBeSeenThroughStaysClear(byte alpha, bool isClear) {
        using var picture = new SKBitmap(1500, 300);
        picture.Erase(new SKColor(255, 0, 0, alpha));
        var (source, target) = (Path.Combine(_root, "source"), Path.Combine(_root, "target"));
        using (var file = File.Create(source)) picture.Encode(file, SKEncodedImageFormat.Png, 100);
        Assert.Equal(isClear, PictureShrinker.Shrink(source, target, 1600, true));
        using var small = SKBitmap.Decode(target);
        Assert.Equal((isClear ? 1100 : 1500, alpha), (small.Width, small.GetPixel(50, 50).Alpha));
    }

    [Fact]
    public void ALargePictureIsReadInStripsWithoutMixingThemUp() {
        using var tall = new SKBitmap(2400, 4200);
        using (var canvas = new SKCanvas(tall)) {
            canvas.Clear(SKColors.Red);
            using var blue = new SKPaint();
            blue.Color = SKColors.Blue;
            canvas.DrawRect(0, 2100, 2400, 2100, blue);
        }

        var (source, target) = (Path.Combine(_root, "source"), Path.Combine(_root, "target"));
        using (var file = File.Create(source)) tall.Encode(file, SKEncodedImageFormat.Png, 100);
        PictureShrinker.Shrink(source, target, 240);
        using var small = SKBitmap.Decode(target);
        Assert.Equal((240, 420), (small.Width, small.Height));
        for (var y = 0; y < 420; y += 7) {
            if (Math.Abs(y - 210) < 10) continue;
            var color = small.GetPixel(120, y);
            Assert.True(y < 210 ? color is { Red: > 230, Blue: < 25 } : color is { Red: < 25, Blue: > 230 }, $"{y} {color}");
        }
    }

    [Fact]
    public void ASmallPictureKeepsItsSize() {
        using var small = Shrink(SKEncodedImageFormat.Png, 40, 30, 300);
        Assert.Equal((40, 30), (small.Width, small.Height));
    }

    [Fact]
    public void APictureThatIsMuchTooTallIsRefused() {
        Assert.Throws<FormatException>(() => Shrink(SKEncodedImageFormat.Png, 10, 2000, 300));
    }
}
