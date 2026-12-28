using System.Numerics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using PadShift.Platform.Windows.Desktop;
using Vector = Avalonia.Vector;

namespace PadShift.Lab.Shell;

/// <summary>
///     What lies behind the window: the user's wallpaper, blurred like frosted glass and in its true place, or the picture
///     of a skin. Windows only blurs when its transparency effects are on, and sharp shapes behind text are hard to look
///     at. The picture stays in memory.
/// </summary>
/// <remarks>UI thread only. Read again when the window is activated or reaches another display, so a rest costs nothing.</remarks>
internal sealed class WallpaperView : Control {
    private const int BlurredWidth = 256, Radius = 7, Passes = 3;
    private readonly Window _window;
    private bool _isLoading;
    private (string Path, bool IsSoft)? _own;
    private Bitmap? _picture;
    private Source? _source;
    private IBrush? _veil;

    public WallpaperView(Window window) {
        _window = window;
        IsHitTestVisible = false;
        window.Activated += (_, _) => Load();
        window.Opened += (_, _) => Load();
        window.PositionChanged += (_, _) => {
            InvalidateVisual();
            if (_source?.Wallpaper is { } shown && !shown.Display.Contains(Middle)) Load();
        };
    }

    /// <summary>Shows what a theme has behind it.</summary>
    public void Use(Theme theme) {
        var skin = theme.Definition;
        (string, bool)? own = skin is { Backdrop: Backdrop.Picture, Picture: { } path } ? (path, skin.IsSoft) : null;
        // Over the picture, so that text stays readable on any of them.
        IsVisible = theme.IsGlass && (own is not null || skin.Backdrop == Backdrop.Wallpaper);
        (_veil, _own) = (theme.Veil, own);
        InvalidateVisual();
        Load();
    }

    private Vector2 Middle => new(
        (float) (_window.Position.X + _window.Bounds.Width * _window.RenderScaling / 2),
        (float) (_window.Position.Y + _window.Bounds.Height * _window.RenderScaling / 2)
    );

    public override void Render(DrawingContext context) {
        if (_picture is not { } picture || _source is not { } source) return;
        var place = PlaceOf(picture.Size, Bounds.Size, false);
        if (source.Wallpaper is { } wallpaper) {
            var (display, scale, corner) = (wallpaper.Display, _window.RenderScaling, this.PointToScreen(default));
            var there = PlaceOf(picture.Size, new Size(display.Width, display.Height), wallpaper.IsStretched);
            place = new Rect(
                (there.X + display.Left - corner.X) / scale, (there.Y + display.Top - corner.Y) / scale,
                there.Width / scale, there.Height / scale
            );
        }

        using (context.PushClip(new Rect(Bounds.Size)))
        using (context.PushRenderOptions(
                   new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.LowQuality }
               ))
            context.DrawImage(picture, place);
        if (_veil is not null) context.FillRectangle(_veil, new Rect(Bounds.Size));
    }

    /// <summary>Where a picture lies on a display that it covers completely.</summary>
    public static Rect PlaceOf(Size picture, Size display, bool isStretched) {
        if (isStretched) return new Rect(display);
        var size = picture * Math.Max(display.Width / picture.Width, display.Height / picture.Height);
        return new Rect(new Point((display.Width - size.Width) / 2, (display.Height - size.Height) / 2), size);
    }

    /// <summary>Blurs one line of pixels with four channels, in place. The ends repeat.</summary>
    public static void BlurLine(byte[] pixels, int start, int step, int count, int radius) {
        var line = new byte[count];
        for (var channel = 0; channel < 4; channel++) {
            for (var i = 0; i < count; i++) line[i] = pixels[start + i * step + channel];
            var sum = 0;
            for (var i = -radius; i <= radius; i++) sum += At(i);
            for (var i = 0; i < count; i++) {
                pixels[start + i * step + channel] = (byte) (sum / (2 * radius + 1));
                sum += At(i + radius + 1) - At(i - radius);
            }
        }

        int At(int i) {
            return line[Math.Clamp(i, 0, count - 1)];
        }
    }

    private async void Load() {
        if (_isLoading || !IsVisible) return;
        _isLoading = true;
        var (middle, before, own) = (Middle, _source, _own);
        try {
            var (source, picture) = await Task.Run(() => Read(middle, own, before));
            if (source != before) (_source, _picture) = (source, picture);
        } catch (Exception e) when (e is COMException or IOException or UnauthorizedAccessException or ArgumentException
                                        or InvalidOperationException or NotSupportedException) {
            // Only decoration. The window's plain color stays.
            (_source, _picture) = (null, null);
        } finally {
            _isLoading = false;
        }

        InvalidateVisual();
        // Another skin was chosen in the meantime.
        if (own != _own) Load();
    }

    private static (Source?, Bitmap?) Read(Vector2 middle, (string Path, bool IsSoft)? own, Source? before) {
        var wallpaper = own is null ? Wallpaper.At(middle) : null;
        if ((own?.Path ?? wallpaper?.Path) is not { } path) return (null, null);
        var source = new Source(path, File.GetLastWriteTimeUtc(path), wallpaper, own?.IsSoft ?? true);
        if (source == before) return (before, null);
        using var file = File.OpenRead(path);
        if (!source.IsSoft) return (source, new Bitmap(file));
        using var small = Bitmap.DecodeToWidth(file, BlurredWidth);
        return (source, Blur(small));
    }

    /// <param name="Wallpaper">Null for the picture of a skin, which fills the window.</param>
    private sealed record Source(string Path, DateTime Written, WallpaperPicture? Wallpaper, bool IsSoft);

    private static WriteableBitmap Blur(Bitmap picture) {
        var (width, height) = (picture.PixelSize.Width, picture.PixelSize.Height);
        var result = new WriteableBitmap(
            picture.PixelSize, new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul
        );
        using var target = result.Lock();
        picture.CopyPixels(new PixelRect(picture.PixelSize), target.Address, target.RowBytes * height, target.RowBytes);
        var pixels = new byte[target.RowBytes * height];
        Marshal.Copy(target.Address, pixels, 0, pixels.Length);
        for (var pass = 0; pass < Passes; pass++) {
            for (var row = 0; row < height; row++) BlurLine(pixels, row * target.RowBytes, 4, width, Radius);
            for (var column = 0; column < width; column++)
                BlurLine(pixels, column * 4, target.RowBytes, height, Radius);
        }

        Marshal.Copy(pixels, 0, target.Address, pixels.Length);
        return result;
    }
}
