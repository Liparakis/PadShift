using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using PadShift.Core.Settings;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Widgets;

/// <summary>A small pointer that shows what an ability does on the way between buttons. Plays a few times, then rests.</summary>
internal sealed class AbilityDemo : Control {
    // Bounded, so a window left open does not animate all day.
    private const int Plays = 4;
    private const double Rest = 0.9;
    private const double Fade = 0.05;
    private const double RippleLength = 0.13;
    public static readonly Size Stage = new(282, 54);

    private static readonly TimeSpan Length = TimeSpan.FromSeconds(3.2);
    private static readonly Geometry Pointer = Geometry.Parse("M0 0L14.5 6L8 8.3L5.6 15Z");

    private static readonly Scene Free = new(
        Geometry.Parse("M12 46C60 50 84 6 134 14S206 52 262 16"),
        [new Point(134, 15), new Point(226, 36)], [(0, 0), (0.9, 1)], []
    );

    // The last part of the way to each button is quick, since the button pulls.
    private static readonly Scene Magnetic = new(
        Geometry.Parse("M12 46Q60 44 84 32Q96 18 114 17Q154 14 190 24Q204 36 226 37"),
        [new Point(114, 17), new Point(226, 37)],
        [(0, 0), (0.28, 0.33), (0.35, 0.48), (0.5, 0.48), (0.72, 0.83), (0.79, 1)],
        [0.33, 0.77]
    );

    private static readonly Scene Jumping = new(
        Geometry.Parse("M12 46Q60 50 126 27H190H254"),
        [new Point(126, 27), new Point(190, 27), new Point(254, 27)],
        [(0, 0), (0.36, 0.49), (0.5, 0.49), (0.54, 0.745), (0.68, 0.745), (0.72, 1)], [0.53, 0.71]
    );

    // Quick between the buttons, and slow on them.
    private static readonly Scene Slowing = new(
        Geometry.Parse("M12 40C50 44 80 22 130 20S210 36 268 34"),
        [new Point(120, 21), new Point(216, 32)],
        [(0, 0), (0.18, 0.3), (0.46, 0.52), (0.6, 0.7), (0.88, 0.9), (0.94, 1)], []
    );

    private Abilities _ability;
    private bool _isPlaying;

    private Scene _scene = Free;
    private TimeSpan? _started;
    private double _time = Rest;

    static AbilityDemo() {
        AffectsRender<AbilityDemo>(TextElement.ForegroundProperty, Tint.AccentProperty);
    }

    public AbilityDemo() {
        (Width, Height) = (Stage.Width, Stage.Height);
    }

    /// <summary>Shows an ability. One that is already playing goes on undisturbed.</summary>
    public void Show(Abilities ability, bool isMoving) {
        if (ability != _ability) {
            _ability = ability;
            _scene = ability switch {
                Abilities.Magnet => Magnetic,
                Abilities.Slowdown => Slowing,
                Abilities.Jumps => Jumping,
                _ => Free
            };
            (_started, _time) = (null, isMoving ? 0 : Rest);
            InvalidateVisual();
        }

        if (!isMoving || _isPlaying) return;
        _started = null;
        NextFrame();
    }

    public override void Render(DrawingContext context) {
        var ink = TextElement.GetForeground(this);
        var at = PlaceAt(_time);
        foreach (var button in _scene.Buttons)
            DrawButton(context, BoxOf(button).Contains(at) ? Tint.Of(this) : ink, button, BoxOf(button).Contains(at));

        using (context.PushOpacity(0.22))
            context.DrawGeometry(null, new Pen(ink, 1.5, new DashStyle([1, 3], 0), PenLineCap.Round), _scene.Path);
        foreach (var landing in _scene.Landings)
            DrawRipple(context, Tint.Of(this), (_time - landing) / RippleLength, PlaceAt(landing + 0.04));

        // Fades out and in again, so the way back to the start is not a jump.
        using (context.PushOpacity(Math.Clamp(Math.Min(_time, 1 - _time) / Fade, 0, 1))) {
            DrawTrail(context, ink);
            using (context.PushTransform(Matrix.CreateTranslation(at.X, at.Y)))
                context.DrawGeometry(ink, new Pen(ink, 1.5, lineJoin: PenLineJoin.Round), Pointer);
        }
    }

    private void DrawButton(DrawingContext context, IBrush? ink, Point button, bool isLit) {
        var box = new RoundedRect(BoxOf(button), 7);
        using (context.PushOpacity(isLit ? 0.32 : 0.1)) context.DrawRectangle(ink, null, box);
        using (context.PushOpacity(isLit ? 1 : 0.45)) context.DrawRectangle(null, new Pen(ink, isLit ? 2 : 1.3), box);
        if (_ability != Abilities.Magnet || isLit) return;
        using (context.PushOpacity(0.3)) {
            context.DrawRectangle(
                null, new Pen(ink, 1.2, new DashStyle([2, 2.5], 0)), new RoundedRect(BoxOf(button).Inflate(5), 12)
            );
        }
    }

    private static void DrawRipple(DrawingContext context, IBrush? ink, double part, Point at) {
        if (part is <= 0 or >= 1) return;
        using (context.PushOpacity(1 - part)) {
            context.DrawRectangle(
                null, new Pen(ink, 1.6), new RoundedRect(BoxOf(at).Inflate(1 + 9 * part), 8 + 8 * part)
            );
        }
    }

    private void DrawTrail(DrawingContext context, IBrush? ink) {
        const int pieces = 8;
        for (var i = 0; i < pieces; i++) {
            var from = Math.Max(0, _time - 0.012 * (pieces - i));
            using (context.PushOpacity(0.55 * (i + 1) / pieces)) {
                context.DrawLine(
                    new Pen(ink, 2.4, lineCap: PenLineCap.Round), PlaceAt(from), PlaceAt(Math.Min(_time, from + 0.012))
                );
            }
        }
    }

    private static Rect BoxOf(Point center) {
        return new Rect(center.X - 20, center.Y - 11, 40, 22);
    }

    private Point PlaceAt(double time) {
        var (from, to, part) = Between(_scene.Steps, s => s.Time, time);
        return _scene.Path.TryGetPointAtDistance(
            _scene.Path.ContourLength * double.Lerp(from.Way, to.Way, part), out var at
        )
            ? at
            : default;
    }

    // The two steps around a time, and how far it is between them. Starts and stops gently.
    private static (T From, T To, double Part) Between<T>(T[] steps, Func<T, double> timeOf, double time) {
        var next = Array.FindIndex(steps, s => timeOf(s) > time);
        if (next == 0) return (steps[0], steps[0], 0);
        if (next < 0) return (steps[^1], steps[^1], 0);
        var part = (time - timeOf(steps[next - 1])) / (timeOf(steps[next]) - timeOf(steps[next - 1]));
        return (steps[next - 1], steps[next], part * part * (3 - 2 * part));
    }

    private void NextFrame() {
        // Out of the window, for example because the widget was hidden.
        _isPlaying = TopLevel.GetTopLevel(this) is not null;
        TopLevel.GetTopLevel(this)?.RequestAnimationFrame(now => {
                _started ??= now;
                var played = (now - _started.Value) / Length;
                _isPlaying = played < Plays;
                _time = _isPlaying ? played % 1 : Rest;
                InvalidateVisual();
                if (_isPlaying) NextFrame();
            }
        );
    }

    /// <param name="Path">Where the pointer goes.</param>
    /// <param name="Steps">How far along the path it is at a time, both from 0 to 1.</param>
    /// <param name="Landings">When it arrives on a button.</param>
    private sealed record Scene(Geometry Path, Point[] Buttons, (double Time, double Way)[] Steps, double[] Landings);
}
