using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Platform.Windows.Native;
using PixelRect = PadShift.Core.Geometry.PixelRect;

namespace PadShift.Lab.Overlay;

/// <summary>Draws the interaction feedback for one display, in physical pixels.</summary>
internal sealed class OverlayCanvas(OverlayState state, PixelRect display) : Control
{
    private readonly FocusRing _ring = new();
    private double _timedView;

    /// <summary>True while something is still moving, so another frame is needed.</summary>
    public bool IsMoving { get; private set; }

    /// <summary>Draws the latest state soon. Counts as moving until that has happened, since only drawing starts a glide.</summary>
    public void Redraw()
    {
        IsMoving = true;
        InvalidateVisual();
    }

    /// <summary>Call when the overlay hides, so the ring appears in its next place instead of sliding there.</summary>
    public void Forget() => _ring.Forget();

    public override void Render(DrawingContext context)
    {
        var scale = 1 / (TopLevel.GetTopLevel(this)?.RenderScaling ?? 1);
        using var _ = context.PushTransform(Matrix.CreateTranslation(-display.Left, -display.Top) * Matrix.CreateScale(scale, scale));
        IsMoving = false;
        var view = state.View;
        var unit = OverlayPalette.Unit(display);
        if (view.State == SessionState.Running)
        {
            ActionLayer.DrawWindow(context, view, unit, state.Symbols, state.Settings.Controls.ControlFor(PadControl.B));
            if (state.IsDeveloperViewOn)
            {
                DeveloperLayer.Draw(context, state, display);
                _ring.Draw(context, view, state.Settings, display, unit);
                IsMoving = _ring.IsMoving;
            }
            else _ring.Forget();
        }

        if (display.Contains(state.Pointer))
        {
            if (view.Keyboard is { } keyboard && view.State == SessionState.Running)
            {
                KeyboardLayer.Draw(context, keyboard, display, state.Symbols, state.Settings.Controls, unit);
                IsMoving |= KeyboardLayer.IsMoving(keyboard);
            }

            if (view.Menu is { } menu && view.State == SessionState.Running) DrawMenu(context, menu, unit);
            DrawGuide(context, unit);
        }

        if (view.DecidedAt == _timedView) return;
        _timedView = view.DecidedAt;
        if (view.Highlight is { } target && !target.Visible.Intersect(display).IsEmpty)
        {
            state.Timings.Highlight.Add((MonotonicClock.Now - view.DecidedAt) * 1000);
        }
    }

    private void DrawMenu(DrawingContext context, QuickMenuView menu, double unit)
    {
        var fade = state.Settings.HighlightAnimationMs / 1000;
        var opacity = fade <= 0 ? 1 : Math.Clamp(state.MenuAge / fade, 0, 1);
        IsMoving |= opacity < 1;
        using var _ = context.PushOpacity(opacity);
        // Opens out of its middle, fast at first.
        var size = 1 - 0.1 * Math.Pow(1 - opacity, 3);
        var area = new Rect(display.Left, display.Top, display.Width, display.Height);
        var (middle, scale) = QuickMenuLayer.PlaceOn(area, unit, state.Settings, new Point(state.MenuPointer.X, state.MenuPointer.Y));
        QuickMenuLayer.Draw(context, area, middle, scale * size, menu, id => menu.Names?.GetValueOrDefault(id) ?? state.NameOf(id), state.Symbols, state.Settings.Controls, state.View.Abilities);
    }

    private void DrawGuide(DrawingContext context, double unit)
    {
        if (state.Guide != Guide.None)
        {
            var fade = state.Settings.HighlightAnimationMs / 1000;
            var opacity = fade <= 0 ? 1 : Math.Clamp(state.GuideAge / fade, 0, 1);
            IsMoving |= opacity < 1;
            using var _ = context.PushOpacity(opacity);
            GuideLayer.DrawHints(context, state.Guide, display, unit, state.Symbols, state.Settings.Controls);
        }

        if (state.Message is { } message) GuideLayer.DrawMessage(context, message, display, unit);
    }
}
