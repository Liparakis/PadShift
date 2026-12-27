using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using PadShift.Core.Scene;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Platform.Windows.Native;
using PixelRect = PadShift.Core.Geometry.PixelRect;

namespace PadShift.Lab.Overlay;

/// <summary>The highlight of the developer view: a ring of light that glides between targets and carries the eyes.</summary>
/// <remarks>Solid: ready. Dotted with closed eyes: the app changed and the target is being checked.</remarks>
internal sealed class FocusRing {
    private const double Gap = 5;
    private const double BadgeWidth = 36;
    private const double BadgeHeight = 13;
    private static readonly ImmutableDashStyle Dots = new([1, 1.5], 0);
    private Rect _from;
    private double _movedAt;

    private Rect _shown;
    private string _target = "";

    /// <summary>True while the ring is still gliding, so another frame is needed.</summary>
    public bool IsMoving { get; private set; }

    /// <summary>Where the ring rests around a target. It leaves the target's own label free.</summary>
    public static Rect Around(Target target, double unit) {
        return new Rect(target.Visible.Left, target.Visible.Top, target.Visible.Width, target.Visible.Height).Inflate(
            Gap * unit
        );
    }

    public void Forget() {
        _target = "";
    }

    public void Draw(DrawingContext context, LabView view, LabSettings settings, PixelRect display, double unit) {
        IsMoving = false;
        if (view.Highlight is not { } target) {
            Forget();
            return;
        }

        // Kept whole at the edge of the display, so it looks the same everywhere.
        var screen =
            new Rect(display.Left, display.Top, display.Width, display.Height).Deflate(
                settings.HighlightThickness * unit
            );
        var around = Around(target, unit);
        Glide(
            target.Id, screen.Intersects(around) ? screen.Intersect(around) : around,
            settings.HighlightAnimationMs / 1000
        );
        var uncertain = view.HighlightState is HighlightState.Suspect or HighlightState.Checking;
        var style = uncertain ? Dots : null;
        var thickness = settings.HighlightThickness * unit;
        var radius = Math.Min(_shown.Height / 2, 12 * unit);
        DrawGlow(context, thickness, radius, unit);
        context.DrawRectangle(null, OverlayPalette.Outline(thickness), _shown, radius, radius);
        context.DrawRectangle(null, new ImmutablePen(Brushes.White, thickness, style), _shown, radius, radius);
        DrawBadge(context, display, unit, !uncertain);
    }

    private void Glide(string id, Rect goal, double duration) {
        var now = MonotonicClock.Now;
        if (_target != id) {
            _from = _target.Length == 0 ? goal : _shown;
            _movedAt = now;
            _target = id;
        }

        var progress = duration <= 0 ? 1 : Math.Clamp((now - _movedAt) / duration, 0, 1);
        var eased = 1 - Math.Pow(1 - progress, 3);
        _shown = new Rect(
            Mix(_from.X, goal.X), Mix(_from.Y, goal.Y), Mix(_from.Width, goal.Width), Mix(_from.Height, goal.Height)
        );
        IsMoving = progress < 1;

        double Mix(double a, double b) {
            return a + (b - a) * eased;
        }
    }

    // Widening translucent rings instead of a blur, which would cost more on every frame of a glide.
    private void DrawGlow(DrawingContext context, double thickness, double radius, double unit) {
        for (var step = 1; step <= 5; step++) {
            var spread = step * 3 * unit;
            var pen = OverlayPalette.Line(Color.FromArgb((byte) (48 / step), 255, 255, 255), 3 * unit);
            context.DrawRectangle(null, pen, _shown.Inflate(thickness / 2 + spread), radius + spread, radius + spread);
        }
    }

    private void DrawBadge(DrawingContext context, PixelRect display, double unit, bool open) {
        var height = BadgeHeight * unit;
        var y = _shown.Top - height / 2 < display.Top ? _shown.Bottom : _shown.Top;
        var center = new Point(_shown.Center.X, y);
        var badge = new Rect(center.X - BadgeWidth * unit / 2, y - height / 2, BadgeWidth * unit, height);
        context.DrawRectangle(OverlayPalette.InkFill, null, badge, height / 2, height / 2);
        Eyes.Draw(context, center, unit, open);
    }
}
