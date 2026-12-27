using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using PadShift.Core.Input;
using PadShift.Core.Motion;
using PadShift.Core.Settings;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Widgets;

/// <summary>Pointer speed for every stick tilt, computed by the code that moves the real pointer. A dot follows the stick.</summary>
internal sealed class ResponsePlot(LabSettings settings) : Control {
    // The scale grows with the speed, so the curve is never cut off. A line marks every 1000 pixels a second.
    private const double LowestScale = 3000;
    private const double SpeedPerLine = 1000;
    private const int Points = 100;

    private static readonly IBrush Shade = new LinearGradientBrush {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops =
            { new GradientStop(Color.FromArgb(105, 0, 0, 0), 0), new GradientStop(Color.FromArgb(10, 0, 0, 0), 1) }
    }.ToImmutable();

    private LabSettings _settings = settings;
    private double _tilt;

    static ResponsePlot() {
        AffectsRender<ResponsePlot>(TextElement.ForegroundProperty, Tint.AccentProperty);
    }

    public LabSettings Settings {
        set {
            _settings = value;
            InvalidateVisual();
        }
    }

    /// <summary>How far the left stick is tilted, from 0 to 1.</summary>
    public double Tilt {
        set {
            var next = Math.Round(Math.Min(1, value), 2);
            if (next == _tilt) return;
            _tilt = next;
            InvalidateVisual();
        }
    }

    private double Scale => Math.Max(LowestScale, _settings.PointerSpeed * 1.08);

    public override void Render(DrawingContext context) {
        var (ink, accent) = (TextElement.GetForeground(this), Tint.Of(this));
        var line = Enumerable.Range(0, Points + 1).Select(i => PlaceOf(i / (double) Points)).ToList();
        for (var speed = 0.0; speed <= Scale; speed += SpeedPerLine) {
            var y = Bounds.Height * (1 - speed / Scale);
            using (context.PushOpacity(0.25))
                context.DrawLine(new Pen(ink, speed == 0 ? 1.5 : 0.6), new Point(0, y), new Point(Bounds.Width, y));
        }

        using (context.PushClip(new Rect(Bounds.Size))) {
            using (context.PushOpacityMask(Shade, new Rect(Bounds.Size))) {
                context.DrawGeometry(
                    accent, null,
                    new PolylineGeometry(
                        [.. line, new Point(Bounds.Width, Bounds.Height), new Point(0, Bounds.Height)], true
                    )
                );
            }

            context.DrawGeometry(
                null, new Pen(accent, 3, lineJoin: PenLineJoin.Round), new PolylineGeometry(line, false)
            );
        }

        var dot = PlaceOf(_tilt);
        if (_tilt > 0) {
            using (context.PushOpacity(0.4))
                context.DrawLine(new Pen(ink, 1.2, new DashStyle([2, 2], 0)), dot, new Point(dot.X, Bounds.Height));
            using (context.PushOpacity(0.25)) context.DrawEllipse(ink, null, dot, 11, 11);
        }

        context.DrawEllipse(ink, null, dot, 6, 6);
    }

    private Point PlaceOf(double tilt) {
        // Without smoothing and build-up, since both depend on time and not on tilt.
        var plain = _settings with { PointerSmoothingMs = 0, PointerAccelerationBoost = 0 };
        var stick = StickFilter.Apply(
            new Vector2((float) tilt, 0), _settings.LeftInnerDeadzone, _settings.LeftOuterDeadzone
        );
        var speed = new PointerMotion().Update(stick, 0, 0.004, plain).X;
        return new Point(Bounds.Width * tilt, Bounds.Height * (1 - Math.Min(1, speed / Scale)));
    }
}
