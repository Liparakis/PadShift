using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using PixelRect = PadShift.Core.Geometry.PixelRect;

namespace PadShift.Lab.Overlay;

/// <summary>
///     Overlay colors and text. Black, white, and gray, with one accent for what is chosen or on. States differ in shape
///     and never only in brightness.
/// </summary>
/// <remarks>
///     UI thread only. The accent and glass are the same for everything PadShift draws, so they are set in one place,
///     by the app window.
/// </remarks>
internal static class OverlayPalette {
    // Laying out text was nearly all the garbage and most of the work of a frame, and the same words are drawn again
    // and again.
    // Nothing gets stale, since the key holds everything a label depends on. Full or at rest, it is emptied.
    private const int MostLabels = 256;
    public static readonly Color Light = Colors.White;
    public static readonly Color Ink = Color.FromRgb(8, 8, 11);
    public static readonly IBrush Text = Brushes.White;
    public static readonly IBrush QuietText = new ImmutableSolidColorBrush(Color.FromRgb(210, 210, 215));
    public static readonly IBrush InkFill = new ImmutableSolidColorBrush(Ink);
    private static readonly IPen Hairline = Line(Color.FromArgb(82, 255, 255, 255), 1);
    private static readonly Typeface Face = new("Helvetica Neue, Helvetica, Arial");
    private static readonly Typeface StrongFace = new("Helvetica Neue, Helvetica, Arial", weight: FontWeight.Bold);
    private static readonly Dictionary<LabelKey, FormattedText> Labels = [];

    /// <summary>What is chosen or on. PadShift's own window uses it too.</summary>
    public static Color Accent { get; private set; } = Colors.White;

    public static IBrush Chosen { get; private set; } = Brushes.White;

    /// <summary>Behind panels. Dark enough for white text, whatever shows through.</summary>
    public static IBrush Shade { get; private set; } = Solid(242, 24, 18, 19);

    /// <summary>Behind a key, and behind a key that is not a letter.</summary>
    public static IBrush Key { get; private set; } = Solid(255, 44, 44, 50);

    public static IBrush Tool { get; private set; } = Solid(255, 28, 28, 33);

    public static void Use(Color accent, bool isGlass) {
        (Accent, Chosen) = (accent, new ImmutableSolidColorBrush(accent));
        (Shade, Key, Tool) = isGlass
            ? (Solid(226, 14, 13, 15), Solid(36, 255, 255, 255), Solid(16, 255, 255, 255))
            : (Solid(242, 24, 18, 19), Solid(255, 44, 44, 50), Solid(255, 28, 28, 33));
    }

    /// <summary>One design pixel on this display. Sizes are chosen for a 1080p screen seen from a couch.</summary>
    public static double Unit(PixelRect display) {
        return Math.Max(0.8, Math.Min(display.Width, display.Height) / 1080.0);
    }

    private static IBrush Solid(byte alpha, byte red, byte green, byte blue) {
        return new ImmutableSolidColorBrush(Color.FromArgb(alpha, red, green, blue));
    }

    // A dark outline below a bright line stays visible on both light and dark apps.
    public static IPen Outline(double thickness) {
        return Line(Ink, thickness + 3);
    }

    public static IPen Line(Color color, double thickness, bool dashed = false) {
        return new ImmutablePen(
            new ImmutableSolidColorBrush(color), thickness, dashed ? new ImmutableDashStyle([3, 2], 0) : null
        );
    }

    /// <summary>Text that is ready to draw. It is shared, so do not change it.</summary>
    public static FormattedText Label(string text, double size, IBrush? brush = null) {
        return Find(new LabelKey(text, size, brush ?? Text, false, 0, false));
    }

    /// <summary>Like <see cref="Label" />, in bold.</summary>
    /// <param name="width">Where lines break, or 0 for a single line.</param>
    public static FormattedText Strong(string text, double size, IBrush? brush = null, double width = 0) {
        return Find(new LabelKey(text, size, brush ?? Text, true, width, false));
    }

    /// <summary>One line that gets smaller when it is wider than its room, as words in other languages can be.</summary>
    public static FormattedText Fitted(string text, double size, double room, IBrush? brush = null, bool isStrong = false) {
        var key = new LabelKey(text, size, brush ?? Text, isStrong, 0, false);
        var width = Find(key).Width;
        return width <= room ? Find(key) : Find(key with { Size = size * room / width });
    }

    /// <summary>Like <see cref="Label" />, centered on at most two lines and cut off after them.</summary>
    public static FormattedText Centered(string text, double size, IBrush brush, double width) {
        return Find(new LabelKey(text, size, brush, false, width, true));
    }

    /// <summary>Gives back the memory of the labels. They are made again when they are drawn.</summary>
    public static void ForgetLabels() {
        Labels.Clear();
    }

    private static FormattedText Find(LabelKey key) {
        if (Labels.TryGetValue(key, out var known)) return known;
        var label = new FormattedText(
            key.Text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, key.IsStrong ? StrongFace : Face,
            key.Size, key.Brush
        );
        if (key.Width > 0) label.MaxTextWidth = key.Width;
        if (key.IsCentered) {
            (label.MaxLineCount, label.TextAlignment, label.Trimming) =
                (2, TextAlignment.Center, TextTrimming.CharacterEllipsis);
        }

        if (Labels.Count >= MostLabels) Labels.Clear();
        Labels.Add(key, label);
        return label;
    }

    public static void Plate(DrawingContext context, string text, double size, Point corner) {
        var label = Label(text, size);
        var padding = size * 0.5;
        context.DrawRectangle(
            Shade, null, new Rect(corner.X, corner.Y, label.Width + padding * 2, label.Height + padding), 6, 6
        );
        context.DrawText(label, new Point(corner.X + padding, corner.Y + padding / 2));
    }

    /// <summary>A dark capsule with a light edge, which stands out on any background.</summary>
    public static void Pill(DrawingContext context, Rect box) {
        var radius = box.Height / 2;
        context.DrawRectangle(Shade, Outline(0), box, radius, radius);
        context.DrawRectangle(null, Hairline, box, radius, radius);
    }

    private readonly record struct LabelKey(
        string Text,
        double Size,
        IBrush Brush,
        bool IsStrong,
        double Width,
        bool IsCentered
    );
}
