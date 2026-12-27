using Avalonia.Controls;
using Avalonia.Media;
using Path = Avalonia.Controls.Shapes.Path;

namespace PadShift.Lab.Shell;

/// <summary>Draws an outline. Its own corner belongs at the corner of <see cref="ButtonOutline.Box" />.</summary>
internal sealed class OutlineView : Canvas {
    public OutlineView(ButtonOutline outline, Theme theme) {
        IsHitTestVisible = false;
        // The parts below can be light or dark, so the line needs an edge of its own.
        foreach (var (ink, width) in new[] { (theme.Paper, 7), (theme.Accent, 3) }) {
            var line = new Path
                { Data = outline.Shape, Stroke = ink, StrokeThickness = width, StrokeJoin = PenLineJoin.Round };
            SetLeft(line, -outline.Box.X);
            SetTop(line, -outline.Box.Y);
            Children.Add(line);
        }
    }
}
