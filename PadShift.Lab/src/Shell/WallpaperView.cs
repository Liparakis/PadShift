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
///     The user's wallpaper behind the window, blurred like frosted glass and in its true place. Windows only blurs when
///     its
///     transparency effects are on, and sharp shapes behind text are hard to look at. The picture stays in memory.
/// </summary>
/// <remarks>UI thread only. Read again when the window is activated or reaches another display, so a rest costs nothing.</remarks>
internal sealed class WallpaperView : Control {
    private const int BlurredWidth = 256, Radius = 7, Passes = 3;
    private readonly Window _window;
    private Bitmap? _blurred;
    private bool _isLoading;
    private (WallpaperPicture Picture, DateTime Written)? _source;

    public WallpaperView(Window window) {
        _window = window;
        IsHitTestVisible = false;
        window.Activated += (_, _) => Load();
        window.Opened += (_, _) => Load();
        window.PositionChanged += (_, _) => {
            InvalidateVisual();
            if (_source is { } source && !source.Picture.Display.Contains(Middle)) Load();
        };
    }

    /// <summary>Drawn over the picture, so that text stays readable on any wallpaper.</summary>
    public IBrush? Veil {
        get;
        set => (field, _) = (value, Redraw());
    }

    private Vector2 Middle => new(
        (float) (_window.Position.X + _window.Bounds.Width * _window.RenderScaling / 2),
        (float) (_window.Position.Y + _window.Bounds.Height * _window.RenderScaling / 2)
    );

    public override void Render(DrawingContext context) {
        if (_blurred is not { } blurred || _source is not { } source) return;
        var (display, scale) = (source.Picture.Display, _window.RenderScaling);
        var corner = this.PointToScreen(default);
        var place = PlaceOf(blurred.Size, new Size(display.Width, display.Height), source.Picture.IsStretched);
        var screen = new Rect(
            (place.X + display.Left - corner.X) / scale, (place.Y + display.Top - corner.Y) / scale,
            place.Width / scale, place.Height / scale
        );
        using (context.PushClip(new Rect(Bounds.Size)))
        using (context.PushRenderOptions(
                   new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.MediumQuality }
               ))
            context.DrawImage(blurred, screen);
        if (Veil is not null) context.FillRectangle(Veil, new Rect(Bounds.Size));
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

    private bool Redraw() {
        InvalidateVisual();
        return true;
    }

    private async void Load() {
        if (_isLoading || !IsVisible) return;
        _isLoading = true;
        var (middle, before) = (Middle, _source);
        try {
            var (source, blurred) = await Task.Run(() => Read(middle, before));
            if (source == before) return;
            (_source, _blurred) = (source, blurred);
            InvalidateVisual();
        } catch (Exception e) when (e is COMException or IOException or UnauthorizedAccessException or ArgumentException
                                        or InvalidOperationException or NotSupportedException) {
            // Only decoration. The window's plain color stays.
            (_source, _blurred) = (null, null);
            InvalidateVisual();
        } finally {
            _isLoading = false;
        }
    }

    private static ((WallpaperPicture, DateTime)?, Bitmap?) Read(Vector2 middle, (WallpaperPicture, DateTime)? before) {
        if (Wallpaper.At(middle) is not { } picture) return (null, null);
        var source = (picture, File.GetLastWriteTimeUtc(picture.Path));
        if (source == before) return (before, null);
        using var file = File.OpenRead(picture.Path);
        using var small = Bitmap.DecodeToWidth(file, BlurredWidth);
        return (source, Blur(small));
    }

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
