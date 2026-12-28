using SkiaSharp;

namespace PadShift.Lab.Storage;

/// <summary>
///     Makes a small copy of a picture from outside. It is read row by row, so a large one needs little memory, and
///     only
///     its colors are kept.
/// </summary>
internal static class PictureShrinker {
    private const long MostPixels = 50_000_000;

    // What is unpacked at once of formats that cannot be read row by row. 16 MB.
    private const int MostPixelsAtOnce = 4_000_000;
    private const int Quality = 90;
    private const int WidestClear = 1100;

    /// <param name="width">The most it gets. A smaller picture keeps its size.</param>
    /// <param name="staysClear">Whether what can be seen through stays that way. Otherwise it gets black.</param>
    /// <returns>Whether it can be seen through somewhere. It is a WebP then, and otherwise a JPEG.</returns>
    /// <exception cref="FormatException">It is no picture, or too large.</exception>
    /// <exception cref="IOException">It could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">It could not be written.</exception>
    public static bool Shrink(string source, string target, int width, bool staysClear = false) {
        using var codec = SKCodec.Create(source) ?? throw new FormatException(Texts.Of("skin.this_is_not_a_picture"));
        var whole = codec.Info;
        if (whole.Width <= 0 || whole.Height <= 0) throw new FormatException(Texts.Of("skin.this_is_not_a_picture"));
        var part = Math.Min(1.0, width / (double) whole.Width);
        var height = Math.Max(1, (int) Math.Round(whole.Height * part));
        if ((long) whole.Width * whole.Height > MostPixels || height > 4 * width)
            throw new FormatException(Texts.Of("skin.the_picture_is_too_large"));
        using var small = new SKBitmap(Colors(Math.Min(width, whole.Width), height));
        // Some formats can skip most of the work, but only in steps of their own.
        var size = codec.GetScaledDimensions((float) part);
        if (size.Width < small.Width || size.Height < small.Height) size = whole.Size;
        Read(codec, Colors(size.Width, size.Height), small);
        using var upright = Turn(small, codec.EncodedOrigin, staysClear ? SKColors.Transparent : SKColors.Black);
        // A JPEG is unpacked in less memory, since it can be made smaller on the way.
        var isClear = staysClear && CanBeSeenThrough(upright);
        // Packing a WebP takes several times the memory of the picture itself.
        using var less = isClear && upright.Width > WidestClear
            ? upright.Resize(
                Colors(WidestClear, Math.Max(1, upright.Height * WidestClear / upright.Width)),
                new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear)
            )
            : null;
        if (less is not null) upright.Reset();
        using var file = File.Create(target);
        if (!(less ?? upright).Encode(file, isClear ? SKEncodedImageFormat.Webp : SKEncodedImageFormat.Jpeg, Quality))
            throw new IOException(Texts.Of("skin.this_is_not_a_picture"));
        return isClear;
    }

    private static bool CanBeSeenThrough(SKBitmap picture) {
        var pixels = picture.GetPixelSpan();
        for (var i = 3; i < pixels.Length; i += 4)
            if (pixels[i] < 255)
                return true;
        return false;
    }

    private static SKImageInfo Colors(int width, int height) {
        return new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
    }

    private static void Read(SKCodec codec, SKImageInfo info, SKBitmap small) {
        var sums = new Sums(info, small);
        if (codec.StartScanlineDecode(info) == SKCodecResult.Success &&
            codec.ScanlineOrder == SKCodecScanlineOrder.TopDown) {
            using var row = new SKBitmap(Colors(info.Width, 1));
            for (var y = 0; y < info.Height; y++) {
                if (codec.GetScanlines(row.GetPixels(), 1, info.RowBytes) != 1)
                    throw new FormatException(Texts.Of("skin.this_is_not_a_picture"));
                sums.Add(row.GetPixelSpan(), y);
            }

            return;
        }

        // Others give a strip at a time. Each starts from the top again, so they are as high as memory allows.
        var strip = Math.Min(info.Height, Math.Max(1, MostPixelsAtOnce / info.Width));
        using var part = new SKBitmap(Colors(info.Width, strip));
        for (var top = 0; top < info.Height; top += strip) {
            var rows = Math.Min(strip, info.Height - top);
            var options = new SKCodecOptions(new SKRectI(0, top, info.Width, top + rows));
            var isWhole = rows == info.Height;
            var result = isWhole
                ? codec.GetPixels(info, part.GetPixels())
                : codec.StartIncrementalDecode(info, part.GetPixels(), info.RowBytes, options);
            if (!isWhole && result == SKCodecResult.Unimplemented)
                throw new FormatException(Texts.Of("skin.the_picture_is_too_large"));
            if (!isWhole && result == SKCodecResult.Success) result = codec.IncrementalDecode(out _);
            if (result != SKCodecResult.Success) throw new FormatException(Texts.Of("skin.this_is_not_a_picture"));
            for (var y = 0; y < rows; y++)
                sums.Add(part.GetPixelSpan().Slice(y * info.RowBytes, info.RowBytes), top + y);
        }
    }

    // Phones store a picture as the sensor saw it, and beside it how it was held.
    private static SKBitmap Turn(SKBitmap picture, SKEncodedOrigin origin, SKColor ground) {
        var degrees = origin switch {
            SKEncodedOrigin.BottomRight =>
                180, SKEncodedOrigin.RightTop => 90, SKEncodedOrigin.LeftBottom => 270, _ => 0
        };
        var isOnItsSide = degrees is 90 or 270;
        var turned = new SKBitmap(
            Colors(isOnItsSide ? picture.Height : picture.Width, isOnItsSide ? picture.Width : picture.Height)
        );
        using var canvas = new SKCanvas(turned);
        canvas.Clear(ground);
        canvas.Translate(turned.Width / 2f, turned.Height / 2f);
        canvas.RotateDegrees(degrees);
        canvas.DrawBitmap(picture, -picture.Width / 2f, -picture.Height / 2f);
        return turned;
    }

    /// <summary>Averages all pixels that become one. Rows come from the top down.</summary>
    private sealed class Sums(SKImageInfo from, SKBitmap to) {
        private const int Channels = 4;
        private readonly long[] _colors = new long[to.Width * Channels];
        private readonly int[] _counts = new int[to.Width];

        public void Add(ReadOnlySpan<byte> row, int y) {
            for (var x = 0; x < from.Width; x++) {
                var at = (int) ((long) x * to.Width / from.Width);
                _counts[at]++;
                for (var c = 0; c < Channels; c++) _colors[at * Channels + c] += row[x * Channels + c];
            }

            var line = (long) y * to.Height / from.Height;
            if (y + 1 < from.Height && (y + 1L) * to.Height / from.Height == line) return;
            var target = to.GetPixelSpan().Slice((int) line * to.RowBytes, to.RowBytes);
            for (var i = 0; i < _colors.Length; i++) target[i] = (byte) (_colors[i] / _counts[i / Channels]);
            Array.Clear(_colors);
            Array.Clear(_counts);
        }
    }
}
