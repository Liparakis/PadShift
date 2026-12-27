using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Windowing;

namespace PadShift.Lab.Overlay;

/// <summary>Feedback for actions in progress: resizing, snapping, or closing a window.</summary>
internal static class ActionLayer {
    private static readonly IBrush SnapFill = new ImmutableSolidColorBrush(Color.FromArgb(46, 255, 255, 255));
    private static readonly IBrush Track = new ImmutableSolidColorBrush(Color.FromRgb(70, 70, 76));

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

        // An outline without a chosen edge is the place where the window will land.
        var isSnapPreview = view.WindowEdges == WindowEdges.None && view.CloseProgress <= 0;
        context.DrawRectangle(isSnapPreview ? SnapFill : null, OverlayPalette.Outline(2 * unit), box, radius, radius);
        context.DrawRectangle(
            null, OverlayPalette.Line(OverlayPalette.Light, 2 * unit, isSnapPreview), box, radius, radius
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
        var label = OverlayPalette.Strong(Texts.Of("action.hold_to_close"), 19 * unit);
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
