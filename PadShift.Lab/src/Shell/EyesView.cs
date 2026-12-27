using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace PadShift.Lab.Shell;

/// <summary>PadShift's two eyes. They look toward what is focused, and are closed while PadShift is not acting.</summary>
internal sealed class EyesView(double unit) : Control {
    private static readonly BoxShadows Shine = new(
        new BoxShadow { Blur = 9, Color = Color.FromArgb(120, 255, 255, 255) }
    );

    private Vector _look;

    public bool IsOpen { get; init; }

    /// <summary>Two upright lights instead of round eyes.</summary>
    public bool IsTall { get; init; }

    /// <summary>A direction of at most length 1.</summary>
    public Vector Look {
        set {
            if (value == _look) return;
            _look = value;
            InvalidateVisual();
        }
    }

    public override void Render(DrawingContext context) {
        var ink = TextElement.GetForeground(this);
        var center = new Rect(Bounds.Size).Center + (IsOpen ? _look * unit * 2.2 : default);
        for (var side = -1; side <= 1; side += 2) {
            var eye = center + new Vector(side * unit * 2.4, 0);
            if (IsOpen && IsTall) {
                var light = new Rect(eye.X - unit * 0.42, eye.Y - unit * 1.35, unit * 0.84, unit * 2.7);
                context.DrawRectangle(ink, null, light, unit * 0.42, unit * 0.42, Shine);
            } else if (IsOpen) context.DrawEllipse(ink, null, eye, unit * 0.72, unit);
            else {
                context.DrawLine(
                    new Pen(ink, unit * 0.45, lineCap: PenLineCap.Round), eye - new Vector(unit, 0),
                    eye + new Vector(unit, 0)
                );
            }
        }
    }
}
