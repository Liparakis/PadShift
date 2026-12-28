using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using PadShift.Core.Input;

namespace PadShift.Lab.Shell;

/// <summary>
///     The rendered pieces of a controller, from back to front. Each file covers the whole sheet with its headroom,
///     so the pieces fit together. In memory only the part that shows something is kept. Made by <c>design/controllers</c>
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
        using var file = AssetLoader.Open(new Uri($"avares://PadShift.Lab/assets/controllers/{name}-lit-glow.webp"));
        using var whole = new Bitmap(file);
        _lightBar = (name, theme.AccentHue, Crop(whole, theme.Highlight));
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
            // What earlier pages left behind goes first, since loading takes the most memory of all.
            GC.Collect();
            Dispatcher.UIThread.Post(GC.Collect, DispatcherPriority.Background);
        }

        _large = (name, Load(name, theme, false));
        return _large.Value.Images;
    }

    private static ControllerImages Load(string name, Theme theme, bool isSmall) {
        return new ControllerImages(Open("triggers"), Open("bumpers"), Open("body", false), Open("parts"));

        // A small controller only shows the type. Nothing on it is ever pressed, like the body of a large one.
        Piece Open(string piece, bool canBePressed = true) {
            using var file = AssetLoader.Open(new Uri($"avares://PadShift.Lab/assets/controllers/{name}-{piece}.webp"));
            using var whole = isSmall ? Bitmap.DecodeToWidth(file, SmallWidth) : new Bitmap(file);
            return Crop(whole, canBePressed && !isSmall ? theme.Foreground : null);
        }
    }

    /// <summary>Frees all images. Only for when no window shows a controller, and each has to be built again after it.</summary>
    public static void Release() {
        foreach (var images in Small.Values.Append(_large?.Images)) images?.Free();
        _lightBar?.Light.Image.Dispose();
        _lightBar?.Light.Lit.Dispose();
        Small.Clear();
        (_large, _lightBar) = (null, null);
    }

    // Most of a sheet is empty, and every pixel takes four bytes here and again on the graphics card.
    private static Piece Crop(Bitmap whole, Color? ink) {
        var (width, height) = (whole.PixelSize.Width, whole.PixelSize.Height);
        var stride = width * 4;
        // One row at a time, since another copy of the whole sheet is 9 MB. Pinned, so it can be written to directly.
        var row = GC.AllocateUninitializedArray<byte>(stride, true);
        var start = Marshal.UnsafeAddrOfPinnedArrayElement(row, 0);

        var (left, top, right, bottom) = (width, height, 0, 0);
        for (var y = 0; y < height; y++) {
            whole.CopyPixels(new PixelRect(0, y, width, 1), start, stride, stride);
            for (var x = 0; x < width; x++) {
                // The opacity is the fourth byte in every format that images decode to.
                if (row[x * 4 + 3] == 0) continue;
                (left, right, top, bottom) = (Math.Min(left, x), Math.Max(right, x + 1), Math.Min(top, y),
                    Math.Max(bottom, y + 1));
            }
        }

        // One empty pixel around it, so that its edges are smoothed as before.
        (left, top, right, bottom) = (Math.Max(left - 1, 0), Math.Max(top - 1, 0), Math.Min(right + 1, width),
            Math.Min(bottom + 1, height));
        var image = Cut(whole.Format, null);
        var lit = ink is null ? image : Cut(PixelFormat.Bgra8888, ink);

        return new Piece(
            image, lit,
            new Rect(
                (double) left / width, (double) top / height, (double) (right - left) / width,
                (double) (bottom - top) / height
            )
        );

        // With a color, only the shape is kept.
        WriteableBitmap Cut(PixelFormat? format, Color? fill) {
            var part = new WriteableBitmap(
                new PixelSize(right - left, bottom - top), whole.Dpi, format, AlphaFormat.Premul
            );
            using var target = part.Lock();
            var length = (right - left) * 4;
            for (var y = top; y < bottom; y++) {
                whole.CopyPixels(new PixelRect(left, y, right - left, 1), start, length, length);
                if (fill is { } color) {
                    for (var i = 0; i < length; i += 4) {
                        var alpha = row[i + 3];
                        (row[i], row[i + 1], row[i + 2]) = ((byte) (color.B * alpha / 255),
                            (byte) (color.G * alpha / 255), (byte) (color.R * alpha / 255));
                    }
                }

                Marshal.Copy(row, 0, target.Address + (y - top) * target.RowBytes, length);
            }

            return part;
        }
    }

    /// <param name="Area">Where the image lies on the sheet, from 0 to 1 in both directions.</param>
    /// <param name="Lit">
    ///     The same shape filled with the theme's ink, for what is pressed. A mask instead would be worked out
    ///     again for every frame.
    /// </param>
    internal sealed record Piece(Bitmap Image, Bitmap Lit, Rect Area);
}
