using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using PadShift.Core.Input;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Widgets;

/// <summary>
/// One line from each action label to the edge of its button. The chosen one stands out.
/// </summary>
internal sealed class WiringView(IReadOnlyDictionary<PadControl, WiringView.Wire> wires) : Control
{
    /// <param name="End">On the edge of the button, so its symbol stays readable.</param>
    internal readonly record struct Wire(Point Label, Point End, Rect Button);

    private PadControl? _chosen;

    static WiringView() => AffectsRender<WiringView>(TextElement.ForegroundProperty, Tint.AccentProperty);

    public PadControl? Chosen
    {
        set
        {
            if (value == _chosen) return;
            _chosen = value;
            InvalidateVisual();
        }
    }

    public override void Render(DrawingContext context)
    {
        var ink = TextElement.GetForeground(this);
        using (context.PushOpacity(0.28))
        {
            foreach (var control in wires.Keys.Where(c => c != _chosen)) DrawWire(context, control, new Pen(ink, 1.2));
        }

        if (_chosen is not { } chosen || !wires.TryGetValue(chosen, out var wire)) return;
        DrawWire(context, chosen, new Pen(Tint.Of(this), 2, lineCap: PenLineCap.Round));
        context.DrawEllipse(Tint.Of(this), null, wire.End, 4, 4);
    }

    // Passes behind the other buttons, so it cannot seem to belong to one of them.
    private void DrawWire(DrawingContext context, PadControl control, Pen pen)
    {
        var others = new GeometryGroup { FillRule = FillRule.NonZero };
        others.Children.AddRange(wires.Where(w => w.Key != control).Select(w => new EllipseGeometry(w.Value.Button.Inflate(2))));
        using var clip = context.PushGeometryClip(new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(Bounds.Size)), others));
        context.DrawGeometry(null, pen, Curve(wires[control].Label, wires[control].End));
    }

    private static StreamGeometry Curve(Point from, Point to)
    {
        var shape = new StreamGeometry();
        using var line = shape.Open();
        var bend = new Vector((to.X - from.X) * 0.5, 0);
        line.BeginFigure(from, false);
        line.CubicBezierTo(from + bend, to - bend, to);
        line.EndFigure(false);
        return shape;
    }
}
