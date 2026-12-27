using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Platform.Windows.Native;
using PixelRect = PadShift.Core.Geometry.PixelRect;

namespace PadShift.Lab.Overlay;

/// <summary>Draws the interaction feedback for one display, in physical pixels.</summary>
internal sealed class OverlayCanvas(OverlayState state, PixelRect display) : Control {
    private const double IslandDelay = 0.045, IslandSeconds = 0.3;

    private readonly FocusRing _ring = new();
    private double _timedView;

    /// <summary>The part of the display that this covers.</summary>
    public PixelRect Area { get; set; }

    /// <summary>How dark the display is behind the wheel, from 0 to 255. <see cref="OverlayWindow" /> has Windows do that.</summary>
    public byte Dimming => (byte) (150 * MenuOpacity);

    private bool HasMenu => state.View.Menu is not null && state.View.State == SessionState.Running &&
                            display.Contains(state.Pointer);

    private double MenuOpacity => !HasMenu ? 0 :
        state.Settings.HighlightAnimationMs is > 0 and var fade ? Math.Clamp(state.MenuAge * 1000 / fade, 0, 1) : 1;

    /// <summary>True while something is still moving, so another frame is needed.</summary>
    public bool IsMoving { get; private set; }

    /// <summary>Draws the latest state soon. Counts as moving until that has happened, since only drawing starts a glide.</summary>
    public void Redraw() {
        IsMoving = true;
        InvalidateVisual();
    }

    /// <summary>Call when the overlay hides, so the ring appears in its next place instead of sliding there.</summary>
    public void Forget() {
        _ring.Forget();
    }

    /// <summary>The part of the display that something will be drawn on, or an empty area.</summary>
    public PixelRect Needed() {
        var (view, unit) = (state.View, OverlayPalette.Unit(display));
        var isRunning = view.State == SessionState.Running;
        if (isRunning && (state.IsDeveloperViewOn || view.WindowOutline is not null)) return display;
        if (!display.Contains(state.Pointer)) return default;
        Rect bounds = default;
        if (isRunning && view.Keyboard is { } keyboard) bounds = KeyboardLayer.AreaOf(keyboard, display, unit);
        if (HasMenu) {
            var (middle, scale) = PlaceOfMenu();
            Add(QuickMenuLayer.AreaOf(middle, scale));
        }

        if (state.Guide != Guide.None || state.Message is not null) {
            // Their size depends on their words, and they are few and seldom shown.
            var drawing = new DrawingGroup();
            using (var context = drawing.Open()) DrawGuide(context, unit);
            Add(drawing.GetBounds());
        }

        // Islands come in from a little further away.
        var room = (int) (60 * unit);
        return bounds.Width <= 0
            ? default
            : new PixelRect(
                (int) bounds.Left - room, (int) bounds.Top - room, (int) bounds.Right + room, (int) bounds.Bottom + room
            ).Intersect(display);

        void Add(Rect area) {
            bounds = bounds.Width <= 0 ? area : bounds.Union(area);
        }
    }

    public override void Render(DrawingContext context) {
        var scale = 1 / (TopLevel.GetTopLevel(this)?.RenderScaling ?? 1);
        using var _ = context.PushTransform(
            Matrix.CreateTranslation(-Area.Left, -Area.Top) * Matrix.CreateScale(scale, scale)
        );
        IsMoving = false;
        Draw(context);
        var view = state.View;
        if (view.DecidedAt == _timedView) return;
        _timedView = view.DecidedAt;
        if (view.Highlight is { } target && !target.Visible.Intersect(display).IsEmpty) {
            state.Timings.Highlight.Add((MonotonicClock.Now - view.DecidedAt) * 1000);
        }
    }

    private void Draw(DrawingContext context) {
        var view = state.View;
        var unit = OverlayPalette.Unit(display);
        if (view.State == SessionState.Running) {
            ActionLayer.DrawWindow(
                context, view, unit, state.Symbols, state.Settings.Controls.ControlFor(PadControl.B)
            );
            if (state.IsDeveloperViewOn) {
                DeveloperLayer.Draw(context, state, display);
                _ring.Draw(context, view, state.Settings, display, unit);
                IsMoving = _ring.IsMoving;
            } else _ring.Forget();
        }

        if (display.Contains(state.Pointer)) {
            if (view.Keyboard is { } keyboard && view.State == SessionState.Running) {
                KeyboardLayer.Draw(
                    context, keyboard, display, state.Symbols, state.Settings.Controls, unit, state.Standing
                );
                IsMoving |= KeyboardLayer.IsMoving(keyboard);
            }

            if (HasMenu) DrawMenu(context, view.Menu!);
            DrawGuide(context, unit);
        }
    }

    private (Point Middle, double Scale) PlaceOfMenu() {
        return QuickMenuLayer.PlaceOn(
            new Rect(display.Left, display.Top, display.Width, display.Height), OverlayPalette.Unit(display),
            state.Settings, new Point(state.MenuPointer.X, state.MenuPointer.Y)
        );
    }

    private void DrawMenu(DrawingContext context, QuickMenuView menu) {
        var opacity = MenuOpacity;
        IsMoving |= opacity < 1;
        using var _ = context.PushOpacity(opacity);
        // Opens out of its middle, fast at first.
        var size = 1 - 0.1 * Math.Pow(1 - opacity, 3);
        var (middle, scale) = PlaceOfMenu();
        QuickMenuLayer.Draw(
            context, middle, scale * size, menu, id => menu.Names?.GetValueOrDefault(id) ?? state.NameOf(id),
            state.Symbols, state.Settings.Controls, state.View.Abilities
        );
    }

    // Fast at first.
    private static double Eased(double part) {
        return 1 - Math.Pow(1 - Math.Clamp(part, 0, 1), 3);
    }

    private void DrawGuide(DrawingContext context, double unit) {
        if (state.Guide != Guide.None) {
            // Each island follows the one before it, fast at first, and all leave together.
            var isStill = state.Settings.HighlightAnimationMs <= 0;

            double PartOf(int island) {
                return isStill ? 1 : Eased((state.GuideAge - island * IslandDelay) / IslandSeconds);
            }

            var rest = isStill ? 1 : Math.Clamp(state.GuideRest / OverlayState.LeavingSeconds, 0, 1);
            IsMoving |= PartOf(GuideLayer.CountOf(state.Guide) - 1) < 1 || rest < 1;
            using var _ = context.PushOpacity(rest);
            GuideLayer.DrawHints(context, state.Guide, display, unit, state.Symbols, state.Settings.Controls, PartOf);
        }

        if (state.Message is not { } message) return;
        var part = state.Settings.HighlightAnimationMs <= 0
            ? 1
            : Math.Min(
                Eased(state.MessageAge / IslandSeconds),
                Math.Clamp(state.MessageRest / OverlayState.LeavingSeconds, 0, 1)
            );
        IsMoving |= part < 1;
        GuideLayer.DrawMessage(context, message, display, unit, part);
    }
}
