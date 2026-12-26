using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using PixelRect = PadShift.Core.Geometry.PixelRect;

namespace PadShift.Lab.Overlay;

/// <summary>
/// Overlay colors and text. Black, white, and gray, with one accent for what is chosen or on. States differ in shape and never only in brightness.
/// </summary>
internal static class OverlayPalette
{
    public static readonly Color Light = Colors.White;
    public static readonly Color Ink = Color.FromRgb(8, 8, 11);
    /// <summary>What is chosen or on. PadShift's own window uses it too.</summary>
    public static readonly Color Accent = Color.FromRgb(251, 113, 133);
    public static readonly IBrush Chosen = new ImmutableSolidColorBrush(Accent);
    public static readonly IBrush Text = Brushes.White;
    public static readonly IBrush QuietText = new ImmutableSolidColorBrush(Color.FromRgb(210, 210, 215));
    public static readonly IBrush InkFill = new ImmutableSolidColorBrush(Ink);
    public static readonly IBrush Shade = new ImmutableSolidColorBrush(Color.FromArgb(242, 24, 18, 19));
    private static readonly IPen Hairline = Line(Color.FromArgb(82, 255, 255, 255), 1);
    private static readonly Typeface Face = new("Helvetica Neue, Helvetica, Arial");

    /// <summary>One design pixel on this display. Sizes are chosen for a 1080p screen seen from a couch.</summary>
    public static double Unit(PixelRect display) => Math.Max(0.8, Math.Min(display.Width, display.Height) / 1080.0);

    // A dark outline below a bright line stays visible on both light and dark apps.
    public static IPen Outline(double thickness) => Line(Ink, thickness + 3);

    public static IPen Line(Color color, double thickness, bool dashed = false) =>
        new ImmutablePen(new ImmutableSolidColorBrush(color), thickness, dashed ? new ImmutableDashStyle([3, 2], 0) : null);

    public static FormattedText Label(string text, double size, IBrush? brush = null) =>
        new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, size, brush ?? Text);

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
