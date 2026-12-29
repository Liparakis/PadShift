using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using PadShift.Core.Input;
using SkiaSharp;

namespace PadShift.Lab.Shell;

/// <summary>
///     The rendered pieces of a controller, from back to front. Each file covers the whole sheet with its headroom,
///     so the pieces fit together. In memory only the part that shows something is kept. Made by
///     <c>design/controllers</c>
///     .
/// </summary>
internal sealed record ControllerImages(
    ControllerImages.Piece Triggers,
    ControllerImages.Piece Bumpers,
    ControllerImages.Piece Body,
    ControllerImages.Piece Parts
) {
    private const int SmallWidth = 240;

    /// <summary>
    ///     Decoded images, because the window is rebuilt on every change. Files in the app never change, so
    ///     nothing goes stale. Only the last large set is kept, and one small set per type and theme.
    ///     Used on the UI thread only.
    /// </summary>
    private static readonly Dictionary<string, ControllerImages> Small = [];

    private static (string Name, ControllerImages Images)? _large;

    // Apart from the rest, so another accent does not load everything again.
    private static (string Name, int Hue, Piece Light)? _lightBar;

    /// <summary>The light bar of the lit controllers that have one. <see cref="Piece.Lit"/> has the accent.</summary>
    public static Piece? LightBarOf(ControllerType type, Theme theme) {
        var name = NameOf(type);
        if (!theme.IsDark || !theme.Style.IsLit || name is not ("dualsense" or "dualshock_4")) return null;
        if (_lightBar is { } last && last.Name == name && last.Hue == theme.AccentHue) return last.Light;
        _lightBar = (name, theme.AccentHue, Open($"{name}-lit-glow", theme.Highlight));
        return _lightBar.Value.Light;
    }

    private static string NameOf(ControllerType type) {
        return type.Look.Id[(type.Look.Id.LastIndexOf('/') + 1)..];
    }

    private void Free() {
        foreach (var piece in new[] { Triggers, Bumpers, Body, Parts }) {
            piece.Image.Dispose();
            piece.Lit.Dispose();
        }
    }

    public static ControllerImages Of(ControllerType type, Theme theme, bool isSmall) {
        var name =
            $"{NameOf(type)}-{(!theme.IsDark ? "light" : theme.Style.IsLit ? "lit" : "dark")}";
        if (isSmall) {
            if (!Small.TryGetValue(name, out var small)) Small[name] = small = Load(name, theme, true);
            return small;
        }

        if (_large?.Name == name) return _large.Value.Images;
        // The set before is still shown until the page is built again, so it cannot be freed here. The runtime does not
        // see how much memory it takes, and would keep several of them.
        if (_large is not null) {
            // What earlier pages left behind goes first, since loading takes the most memory of all. The images are
            // only freed once their finalizers ran.
            _large = null;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            Dispatcher.UIThread.Post(GC.Collect, DispatcherPriority.Background);
        }

        _large = (name, Load(name, theme, false));
        return _large.Value.Images;
    }

    private static ControllerImages Load(string name, Theme theme, bool isSmall) {
        // Nothing on the body is ever pressed. A small controller only shows the type.
        return isSmall
            ? new ControllerImages(Small("triggers"), Small("bumpers"), Small("body"), Small("parts"))
            : new ControllerImages(Large("triggers"), Large("bumpers"), Open($"{name}-body", null), Large("parts"));

        Piece Large(string piece) => Open($"{name}-{piece}", theme.Foreground);

        Piece Small(string piece) {
            using var file = AssetLoader.Open(AddressOf($"{name}-{piece}"));
            var image = Bitmap.DecodeToWidth(file, SmallWidth);
            return new Piece(image, image, new Rect(0, 0, 1, 1));
        }
    }

    private static Uri AddressOf(string file) {
        return new Uri($"avares://PadShift.Lab/assets/controllers/{file}.webp");
    }

    /// <summary>Frees all images. Only for when no window shows a controller, and each has to be built again after
    /// it.</summary>
    public static void Release() {
        foreach (var images in Small.Values.Append(_large?.Images)) images?.Free();
        _lightBar?.Light.Image.Dispose();
        _lightBar?.Light.Lit.Dispose();
        Small.Clear();
        (_large, _lightBar) = (null, null);
    }

    // Most of a sheet is empty, and every pixel takes four bytes here and again on the graphics card. Only the rest is
    // decoded, since a whole sheet is 9 MB.
    private static Piece Open(string name, Color? ink) {
        using var file = AssetLoader.Open(AddressOf(name));
        using var data = SKData.Create(file);
        using var codec = SKCodec.Create(data);
        var (width, height) = (codec.Info.Width, codec.Info.Height);
        var area = AreaOf(codec);
        var image = New();
        using (var target = image.Lock()) {
            var result = codec.GetPixels(
                new SKImageInfo(area.Width, area.Height, SKColorType.Bgra8888, SKAlphaType.Premul), target.Address,
                target.RowBytes, new SKCodecOptions(area)
            );
            if (result != SKCodecResult.Success) throw new InvalidOperationException($"{name} was not read: {result}");
        }

        return new Piece(
            image, ink is { } color ? Filled(color) : image,
            new Rect(
                (double) area.Left / width, (double) area.Top / height, (double) area.Width / width,
                (double) area.Height / height
            )
        );

        WriteableBitmap New() {
            return new WriteableBitmap(
                new PixelSize(area.Width, area.Height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul
            );
        }

        // Only the shape is kept.
        WriteableBitmap Filled(Color color) {
            var filled = New();
            using var from = image.Lock();
            using var to = filled.Lock();
            var row = new byte[area.Width * 4];
            for (var y = 0; y < area.Height; y++) {
                Marshal.Copy(from.Address + y * from.RowBytes, row, 0, row.Length);
                for (var i = 0; i < row.Length; i += 4) {
                    var alpha = row[i + 3];
                    (row[i], row[i + 1], row[i + 2]) = ((byte) (color.B * alpha / 255), (byte) (color.G * alpha / 255),
                        (byte) (color.R * alpha / 255));
                }

                Marshal.Copy(row, 0, to.Address + y * to.RowBytes, row.Length);
            }

            return filled;
        }
    }

    /// <summary>The part of a sheet that shows something, found in a much smaller copy of it.</summary>
    private static SKRectI AreaOf(SKCodec codec) {
        const int smaller = 4;
        // Edges that are too faint for the small copy.
        const int more = 2 * smaller;
        var (width, height) = (codec.Info.Width, codec.Info.Height);
        using var small = new SKBitmap(
            new SKImageInfo(width / smaller, height / smaller, SKColorType.Bgra8888, SKAlphaType.Premul)
        );
        var result = codec.GetPixels(small.Info, small.GetPixels());
        if (result != SKCodecResult.Success) throw new InvalidOperationException(
            $"A controller was not read: {result}"
        );
        var (left, top, right, bottom) = (width, height, 0, 0);
        var pixels = small.GetPixelSpan();
        for (var y = 0; y < small.Height; y++) {
            for (var x = 0; x < small.Width; x++) {
                if (pixels[y * small.RowBytes + x * 4 + 3] == 0) continue;
                (left, right) = (Math.Min(left, x * smaller), Math.Max(right, (x + 1) * smaller));
                (top, bottom) = (Math.Min(top, y * smaller), Math.Max(bottom, (y + 1) * smaller));
            }
        }

        // The format can only start at an even pixel.
        return new SKRectI(
            Math.Max(0, left - more) & ~1, Math.Max(0, top - more) & ~1, Math.Min(width, right + more),
            Math.Min(height, bottom + more)
        );
    }

    /// <param name="Area">Where the image lies on the sheet, from 0 to 1 in both directions.</param>
    /// <param name="Lit">
    ///     The same shape filled with the theme's ink, for what is pressed. A mask instead would be worked out
    ///     again for every frame.
    /// </param>
    internal sealed record Piece(Bitmap Image, Bitmap Lit, Rect Area);
}
