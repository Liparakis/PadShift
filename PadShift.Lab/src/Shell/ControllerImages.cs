using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using PadShift.Core.Input;

namespace PadShift.Lab.Shell;

/// <summary>
/// The rendered pieces of a controller, from back to front. Each covers the whole sheet with its headroom,
/// so the pieces fit together when drawn at the same place. Made by <c>design/controllers</c>.
/// </summary>
internal sealed record ControllerImages(ControllerImages.Piece Triggers, ControllerImages.Piece Bumpers, Bitmap Body, ControllerImages.Piece Parts)
{
    /// <param name="Lit">The same shape filled with the theme's ink, for what is pressed.</param>
    internal sealed record Piece(Bitmap Plain, Bitmap Lit);

    private const int SmallWidth = 240;

    /// <summary>
    /// Decoded images, because the window is rebuilt on every change. Files in the app never change, so
    /// nothing goes stale. Only the last large set is kept, and one small set per type and theme.
    /// Used on the UI thread only.
    /// </summary>
    private static readonly Dictionary<string, ControllerImages> Small = [];
    private static (string Name, ControllerImages Images)? _large;

    public static ControllerImages Of(ControllerType type, Theme theme, bool isSmall)
    {
        var name = $"{type.Look.Id[(type.Look.Id.LastIndexOf('/') + 1)..]}-{(theme.Variant == ThemeVariant.Dark ? "dark" : "light")}";
        if (isSmall)
        {
            if (!Small.TryGetValue(name, out var small)) Small[name] = small = Load(name, theme, true);
            return small;
        }

        if (_large?.Name != name) _large = (name, Load(name, theme, false));
        return _large.Value.Images;
    }

    private static ControllerImages Load(string name, Theme theme, bool isSmall)
    {
        return new(Movable("triggers"), Movable("bumpers"), Open("body"), Movable("parts"));

        // A small controller only shows the type. Nothing on it is ever pressed.
        Piece Movable(string piece)
        {
            var plain = Open(piece);
            return new Piece(plain, isSmall ? plain : Fill(plain, theme.Foreground));
        }

        Bitmap Open(string piece)
        {
            using var file = AssetLoader.Open(new Uri($"avares://PadShift.Lab/assets/controllers/{name}-{piece}.webp"));
            return isSmall ? Bitmap.DecodeToWidth(file, SmallWidth) : new Bitmap(file);
        }
    }

    private static WriteableBitmap Fill(Bitmap image, Color ink)
    {
        var lit = new WriteableBitmap(image.PixelSize, image.Dpi, PixelFormat.Bgra8888, AlphaFormat.Premul);
        using var target = lit.Lock();
        var bytes = new byte[target.RowBytes * image.PixelSize.Height];
        // Only the opacity is kept. It is the fourth byte in every format that images decode to.
        image.CopyPixels(new PixelRect(image.PixelSize), target.Address, bytes.Length, target.RowBytes);
        Marshal.Copy(target.Address, bytes, 0, bytes.Length);
        for (var i = 0; i < bytes.Length; i += 4)
        {
            var alpha = bytes[i + 3];
            (bytes[i], bytes[i + 1], bytes[i + 2]) = ((byte)(ink.B * alpha / 255), (byte)(ink.G * alpha / 255), (byte)(ink.R * alpha / 255));
        }

        Marshal.Copy(bytes, 0, target.Address, bytes.Length);
        return lit;
    }
}
