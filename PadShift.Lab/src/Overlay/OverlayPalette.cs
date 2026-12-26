using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using PixelRect = PadShift.Core.Geometry.PixelRect;

namespace PadShift.Lab.Overlay;

/// <summary>
/// Overlay colors and text. Black, white, and gray, with one accent for what is chosen or on. States differ in shape and never only in brightness.
/// </summary>
/// <remarks>UI thread only. The accent and glass are the same for everything PadShift draws, so they are set in one place, by the app window.</remarks>
internal static class OverlayPalette
{
    public static readonly Color Light = Colors.White;
    public static readonly Color Ink = Color.FromRgb(8, 8, 11);
    /// <summary>What is chosen or on. PadShift's own window uses it too.</summary>
    public static Color Accent { get; private set; } = Colors.White;
    public static IBrush Chosen { get; private set; } = Brushes.White;
    /// <summary>Behind panels. Dark enough for white text, whatever shows through.</summary>
    public static IBrush Shade { get; private set; } = Solid(242, 24, 18, 19);
    /// <summary>Behind a key, and behind a key that is not a letter.</summary>
    public static IBrush Key { get; private set; } = Solid(255, 44, 44, 50);
    public static IBrush Tool { get; private set; } = Solid(255, 28, 28, 33);
    public static readonly IBrush Text = Brushes.White;
    public static readonly IBrush QuietText = new ImmutableSolidColorBrush(Color.FromRgb(210, 210, 215));
    public static readonly IBrush InkFill = new ImmutableSolidColorBrush(Ink);
    private static readonly IPen Hairline = Line(Color.FromArgb(82, 255, 255, 255), 1);
    private static readonly Typeface Face = new("Helvetica Neue, Helvetica, Arial");
    private static readonly Typeface StrongFace = new("Helvetica Neue, Helvetica, Arial", weight: FontWeight.Bold);

    public static void Use(Color accent, bool isGlass)
    {
        (Accent, Chosen) = (accent, new ImmutableSolidColorBrush(accent));
        (Shade, Key, Tool) = isGlass
            ? (Solid(226, 14, 13, 15), Solid(36, 255, 255, 255), Solid(16, 255, 255, 255))
            : (Solid(242, 24, 18, 19), Solid(255, 44, 44, 50), Solid(255, 28, 28, 33));
    }

    /// <summary>One design pixel on this display. Sizes are chosen for a 1080p screen seen from a couch.</summary>
    public static double Unit(PixelRect display) => Math.Max(0.8, Math.Min(display.Width, display.Height) / 1080.0);

    private static IBrush Solid(byte alpha, byte red, byte green, byte blue) => new ImmutableSolidColorBrush(Color.FromArgb(alpha, red, green, blue));

    // A dark outline below a bright line stays visible on both light and dark apps.
    public static IPen Outline(double thickness) => Line(Ink, thickness + 3);

    public static IPen Line(Color color, double thickness, bool dashed = false) =>
        new ImmutablePen(new ImmutableSolidColorBrush(color), thickness, dashed ? new ImmutableDashStyle([3, 2], 0) : null);

    public static FormattedText Label(string text, double size, IBrush? brush = null) =>
        new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, size, brush ?? Text);

    public static FormattedText Strong(string text, double size) => new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, StrongFace, size, Text);

    public static void Plate(DrawingContext context, string text, double size, Point corner)
    {
        var label = Label(text, size);
        var padding = size * 0.5;
        context.DrawRectangle(Shade, null, new Rect(corner.X, corner.Y, label.Width + padding * 2, label.Height + padding), 6, 6);
        context.DrawText(label, new Point(corner.X + padding, corner.Y + padding / 2));
    }

    /// <summary>A dark capsule with a light edge, which stands out on any background.</summary>
    public static void Pill(DrawingContext context, Rect box)
    {
        var radius = box.Height / 2;
        context.DrawRectangle(Shade, Outline(0), box, radius, radius);
        context.DrawRectangle(null, Hairline, box, radius, radius);
    }
}
