using System.Numerics;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Windowing;
using PixelRect = PadShift.Core.Geometry.PixelRect;

namespace PadShift.Lab.Overlay;

/// <summary>Feedback for actions in progress: resizing, snapping, or closing a window.</summary>
internal static class ActionLayer {
    private static readonly IBrush Track = new ImmutableSolidColorBrush(Color.FromRgb(70, 70, 76));

    // Thicker than the thickest line, and as high as the round corners.
    private const int Outside = 6, Inside = 14;

    /// <summary>What a part has to cover. The parts do not overlap. Empty when there is nothing to show in it.</summary>
    public static PixelRect AreaOf(OverlayPart part, LabView view, double unit) {
        if (view.WindowOutline is not { } box) return default;
        var (outside, inside) = ((int) Math.Ceiling(Outside * unit), (int) Math.Ceiling(Inside * unit));
        var (left, right) = (box.Left - outside, box.Right + outside);
        var (top, bottom) = (box.Top + inside, box.Bottom - inside);
        return part switch {
            OverlayPart.Top => new PixelRect(left, box.Top - outside, right, top),
            OverlayPart.Bottom => new PixelRect(left, bottom, right, box.Bottom + outside),
            OverlayPart.Left => new PixelRect(left, top, box.Left + inside, bottom),
            OverlayPart.Right => new PixelRect(box.Right - inside, top, right, bottom),
            OverlayPart.Middle when view.CloseProgress > 0 => Around(box.Center, 116 * unit, 38 * unit),
            _ => default
        };
    }

    /// <summary>What to fill when the outline is the place where the window will land. Its corners end below the
    /// line.</summary>
    public static PixelRect LandingOf(LabView view, double unit) {
        if (view.WindowOutline is not { } box || !IsLanding(view)) return default;
        var line = (int) Math.Ceiling(3 * unit);
        return new PixelRect(box.Left + line, box.Top + line, box.Right - line, box.Bottom - line);
    }

    // An outline without a chosen edge.
    private static bool IsLanding(LabView view) {
        return view.WindowEdges == WindowEdges.None && view.CloseProgress <= 0;
    }

    private static PixelRect Around(Vector2 middle, double width, double height) {
        return new PixelRect(
            (int) (middle.X - width), (int) (middle.Y - height), (int) (middle.X + width), (int) (middle.Y + height)
        );
    }

    public static void DrawWindow(
        DrawingContext context,
        LabView view,
        double unit,
        ButtonSymbols symbols,
        PadControl closing
    ) {
        if (view.WindowOutline is not { } outline) return;
        var box = new Rect(outline.Left, outline.Top, outline.Width, outline.Height).Deflate(2 * unit);
        var radius = 10 * unit;
        context.DrawRectangle(null, OverlayPalette.Outline(2 * unit), box, radius, radius);
        context.DrawRectangle(
            null, OverlayPalette.Line(OverlayPalette.Light, 2 * unit, IsLanding(view)), box, radius, radius
        );
        DrawEdge(WindowEdges.Left, box.TopLeft, box.BottomLeft);
        DrawEdge(WindowEdges.Right, box.TopRight, box.BottomRight);
        DrawEdge(WindowEdges.Top, box.TopLeft, box.TopRight);
        DrawEdge(WindowEdges.Bottom, box.BottomLeft, box.BottomRight);
        if (view.CloseProgress > 0) DrawClosing(context, box.Center, view.CloseProgress, unit, symbols, closing);

        void DrawEdge(WindowEdges edge, Point from, Point to) {
            if (!view.WindowEdges.HasFlag(edge)) return;
            context.DrawLine(OverlayPalette.Outline(8 * unit), from, to);
            context.DrawLine(OverlayPalette.Line(OverlayPalette.Light, 8 * unit), from, to);
        }
    }

    private static void DrawClosing(
        DrawingContext context,
        Point center,
        double progress,
        double unit,
        ButtonSymbols symbols,
        PadControl closing
    ) {
        OverlayPalette.Pill(context, new Rect(center.X - 112 * unit, center.Y - 34 * unit, 224 * unit, 68 * unit));
        var label = OverlayPalette.Fitted(Texts.Of("action.hold_to_close"), 19 * unit, 160 * unit, isStrong: true);
        var glyph = 27 * unit;
        var gap = 9 * unit;
        var x = center.X - (glyph + gap + label.Width) / 2;
        ButtonGlyphs.Draw(context, closing, new Point(x, center.Y - 23 * unit), glyph, symbols);
        context.DrawText(label, new Point(x + glyph + gap, center.Y - 9.5 * unit - label.Height / 2));
        var track = new Rect(center.X - 72 * unit, center.Y + 14 * unit, 144 * unit, 5 * unit);
        context.DrawRectangle(Track, null, track, 2.5 * unit, 2.5 * unit);
        context.DrawRectangle(
            OverlayPalette.Chosen, null, track.WithWidth(track.Width * Math.Min(1, progress)), 2.5 * unit, 2.5 * unit
        );
    }
}
