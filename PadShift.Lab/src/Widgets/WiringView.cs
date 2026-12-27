using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PadShift.Core.Input;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Widgets;

/// <summary>
///     A line from an action label to the edge of its button, only for what is focused or pressed. All of them at once
///     hide the controller.
/// </summary>
internal sealed class WiringView(IReadOnlyDictionary<PadControl, WiringView.Wire> wires) : Control {
    private PadControl[] _shown = [];

    static WiringView() {
        AffectsRender<WiringView>(Tint.AccentProperty);
    }

    public void Show(PadControl[] controls) {
        if (controls.SequenceEqual(_shown)) return;
        _shown = controls;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context) {
        foreach (var control in _shown) {
            if (!wires.TryGetValue(control, out var wire)) continue;
            DrawWire(context, control, new Pen(Tint.Of(this), 2, lineCap: PenLineCap.Round));
            context.DrawEllipse(Tint.Of(this), null, wire.End, 4, 4);
        }
    }

    // Passes behind the other buttons, so it cannot seem to belong to one of them.
    private void DrawWire(DrawingContext context, PadControl control, Pen pen) {
        var others = new GeometryGroup { FillRule = FillRule.NonZero };
        others.Children.AddRange(
            wires.Where(w => w.Key != control).Select(w => new EllipseGeometry(w.Value.Button.Inflate(2)))
        );
        using var clip = context.PushGeometryClip(
            new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(Bounds.Size)), others)
        );
        context.DrawGeometry(null, pen, Curve(wires[control].Label, wires[control].End));
    }

    private static StreamGeometry Curve(Point from, Point to) {
        var shape = new StreamGeometry();
        using var line = shape.Open();
        var bend = new Vector((to.X - from.X) * 0.5, 0);
        line.BeginFigure(from, false);
        line.CubicBezierTo(from + bend, to - bend, to);
        line.EndFigure(false);
        return shape;
    }

    /// <param name="End">On the edge of the button, so its symbol stays readable.</param>
    internal readonly record struct Wire(Point Label, Point End, Rect Button);
}
