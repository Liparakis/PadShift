using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Tray;

/// <summary>PadShift's icon: its two eyes on a dark tile, so it can be seen on a light and a dark taskbar.</summary>
internal static class TrayPicture
{
    /// <param name="size">In pixels.</param>
    /// <param name="isAwake">False closes the eyes.</param>
    public static byte[] Draw(int size, bool isAwake)
    {
        var tile = new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(size * 0.28),
            Background = new SolidColorBrush(Color.Parse("#101014")),
            BorderBrush = new SolidColorBrush(Colors.White, 0.28),
            BorderThickness = new Thickness(size / 32.0),
            Child = new EyesView(size * 0.13) { IsOpen = isAwake },
        };
        TextElement.SetForeground(tile, Brushes.White);
        tile.Measure(new Size(size, size));
        tile.Arrange(new Rect(0, 0, size, size));
        using var picture = new RenderTargetBitmap(new PixelSize(size, size));
        picture.Render(tile);
        using var stream = new MemoryStream();
        picture.Save(stream, PngBitmapEncoderOptions.Default);
        return stream.ToArray();
    }
}
