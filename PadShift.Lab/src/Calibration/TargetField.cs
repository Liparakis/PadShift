using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Media;
using PadShift.Core.Calibration;
using PadShift.Core.Scene;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Platform.Windows.Native;
using PixelRect = PadShift.Core.Geometry.PixelRect;

namespace PadShift.Lab.Calibration;

/// <summary>Shows one target after another and measures how each is reached. UI thread only.</summary>
internal sealed class TargetField : Control {
    public static readonly Size Stage = new(900, 400);

    // The first only brings the pointer to a known place. Then every second one is small, near and far, in all
    // directions.
    private static readonly (double X, double Y, double Size)[] Spots = [
        (0.5, 0.5, 60), (0.86, 0.24, 52), (0.66, 0.42, 20), (0.1, 0.72, 44), (0.2, 0.3, 24), (0.7, 0.8, 60),
        (0.93, 0.62, 16),
        (0.36, 0.14, 40), (0.28, 0.32, 18), (0.9, 0.12, 48), (0.55, 0.86, 22), (0.07, 0.12, 56), (0.17, 0.2, 16)
    ];

    private readonly Action<IReadOnlyList<AimTry>> _done;
    private readonly int _round;

    private readonly List<AimTry> _tries = [];
    private Point _from;
    private bool _hasSteered;
    private int _index;
    private bool _isInside;
    private int _overshoots;
    private Point _pointer;
    private double? _reachedAt;
    private double _since = MonotonicClock.Now;

    static TargetField() {
        AffectsRender<TargetField>(TextElement.ForegroundProperty);
    }

    /// <param name="done">Gets the tries once every target was clicked.</param>
    /// <param name="round">Later rounds are mirror images, so they are as hard but not familiar.</param>
    public TargetField(int round, Action<IReadOnlyList<AimTry>> done) {
        (Width, Height, _round, _done) = (Stage.Width, Stage.Height, round, done);
    }

    private double Size => Spots[_index].Size;

    private Point Spot => new(
        (_round == 1 ? 1 - Spots[_index].X : Spots[_index].X) * Stage.Width,
        (_round == 2 ? 1 - Spots[_index].Y : Spots[_index].Y) * Stage.Height
    );

    private bool IsOver => ((Vector) (_pointer - Spot)).Length <= Size / 2;

    /// <summary>The circle where it is on screen, so the pointer is helped as it is in other apps.</summary>
    public PracticeTarget? Practice(Abilities abilities) {
        if (TopLevel.GetTopLevel(this) is null) return null;
        var (from, to) = (this.PointToScreen(Spot - new Vector(Size / 2, Size / 2)),
            this.PointToScreen(Spot + new Vector(Size / 2, Size / 2)));
        var box = new PixelRect(from.X, from.Y, to.X, to.Y);
        return new PracticeTarget(new Target($"practice {_index}", 0, box, box, "Button", ""), abilities);
    }

    /// <summary>Only a target reached with the stick says something about the stick.</summary>
    public void Steered() {
        _hasSteered = true;
    }

    public void Click() {
        if (!IsOver) {
            // Clicking beside the target is what shooting past it feels like.
            if (_hasSteered) _overshoots++;
            return;
        }

        // The first one only brings the pointer to a known place.
        if (_index > 0 && !_hasSteered) return;
        if (_index > 0) {
            _tries.Add(
                new AimTry(
                    ((Vector) (Spot - _from)).Length, Size, MonotonicClock.Now - _since, _overshoots,
                    MonotonicClock.Now - (_reachedAt ?? MonotonicClock.Now)
                )
            );
        }

        if (_index == Spots.Length - 1) {
            _done(_tries);
            return;
        }

        _index++;
        (_from, _since, _overshoots, _isInside, _hasSteered, _reachedAt) =
            (_pointer, MonotonicClock.Now, 0, false, false, null);
        InvalidateVisual();
    }

    public override void Render(DrawingContext context) {
        var ink = TextElement.GetForeground(this);

        // Drawn, so the whole field takes clicks and none reaches what is behind the dialog.
        context.DrawRectangle(Brushes.Transparent, null, new Rect(Stage));
        for (var i = 0; i < Spots.Length; i++) {
            using var _ = context.PushOpacity(i < _index ? 0.9 : 0.2);
            context.DrawEllipse(
                ink, null, new Point(Stage.Width / 2 + (i - (Spots.Length - 1) / 2.0) * 16, Stage.Height - 6), 3, 3
            );
        }

        using (context.PushOpacity(IsOver ? 1 : 0.16)) context.DrawEllipse(ink, null, Spot, Size / 2, Size / 2);
        context.DrawEllipse(null, new Pen(ink, 2.5), Spot, Size / 2, Size / 2);
    }

    protected override void OnPointerMoved(PointerEventArgs e) {
        base.OnPointerMoved(e);
        _pointer = e.GetPosition(this);
        if (_isInside && !IsOver) _overshoots++;
        if (IsOver) _reachedAt ??= MonotonicClock.Now;
        if (_isInside != IsOver) InvalidateVisual();
        _isInside = IsOver;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e) {
        base.OnPointerPressed(e);
        _pointer = e.GetPosition(this);
        e.Handled = true;
        Click();
    }
}
