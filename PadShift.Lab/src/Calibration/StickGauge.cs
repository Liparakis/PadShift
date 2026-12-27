using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using PadShift.Core.Calibration;
using PadShift.Platform.Windows.Native;
using Vector = Avalonia.Vector;

namespace PadShift.Lab.Calibration;

/// <summary>Measures one stick: how much it strays at rest, then how far it tilts all the way round. UI thread only.</summary>
internal sealed class StickGauge : Control {
    private const int Sectors = 12;
    private const double Radius = 90;

    private const double RestSeconds = 2;

    // Farther than any stick drifts, so someone is holding it.
    private const float Touched = 0.4f;

    // Tilts below this do not say how far the stick can go.
    private const float Round = 0.6f;
    private readonly float[] _reach = new float[Sectors];
    private float _rest;
    private double _restingSince = MonotonicClock.Now;
    private Vector2 _tilt;

    static StickGauge() {
        AffectsRender<StickGauge>(TextElement.ForegroundProperty);
    }

    public StickGauge() {
        (Width, Height) = (2 * Radius + 12, 2 * Radius + 12);
    }

    public bool IsRested => MonotonicClock.Now - _restingSince >= RestSeconds;
    public bool IsRound => Array.TrueForAll(_reach, r => r >= Round);
    public StickRange Range => new(_rest, _reach.Min());

    public void Rest(Vector2 tilt) {
        _tilt = tilt;
        if (tilt.Length() > Touched) (_rest, _restingSince) = (0, MonotonicClock.Now);
        else _rest = Math.Max(_rest, tilt.Length());
        InvalidateVisual();
    }

    public void Push(Vector2 tilt) {
        _tilt = tilt;
        if (tilt.Length() > 0.2f) {
            var sector = SectorOf(tilt);
            _reach[sector] = Math.Max(_reach[sector], Math.Min(1, tilt.Length()));
        }

        InvalidateVisual();
    }

    public override void Render(DrawingContext context) {
        var ink = TextElement.GetForeground(this);
        var center = new Point(Width / 2, Height / 2);
        using (context.PushOpacity(0.25)) context.DrawEllipse(null, new Pen(ink, 2), center, Radius, Radius);
        for (var i = 0; i < Sectors; i++) {
            if (_reach[i] < Round) continue;
            var middle = i * Math.Tau / Sectors;
            context.DrawLine(new Pen(ink, 5, lineCap: PenLineCap.Round), At(middle - 0.17), At(middle + 0.17));
        }

        context.DrawEllipse(ink, null, center + new Vector(_tilt.X, _tilt.Y) * (Radius - 18), 13, 13);

        Point At(double angle) {
            return center + new Vector(Math.Cos(angle), Math.Sin(angle)) * Radius;
        }
    }

    private static int SectorOf(Vector2 tilt) {
        return (int) Math.Round((Math.Atan2(tilt.Y, tilt.X) + Math.Tau) / (Math.Tau / Sectors)) % Sectors;
    }
}
