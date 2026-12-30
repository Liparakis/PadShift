using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace PadShift.Lab.Shell;

/// <summary>
///     One outline for the whole window, which slides to whatever is focused. The eye can follow it, instead of
///     searching for it.
/// </summary>
/// <remarks>
///     UI thread only. It lies over everything and follows its button when that moves, for example in a list that
///     scrolls.
/// </remarks>
internal sealed class FocusLight : Control {
    private const double Gap = 4;
    private const double Weight = 2.5;
    private static readonly TimeSpan Pace = TimeSpan.FromMilliseconds(48);
    private readonly Glide _strength;

    private readonly Glide _way;
    private ActionButton? _button;
    private (Rect Box, double Round, double Scale) _from, _goal, _shown;
    private Visual? _layer;

    public FocusLight() {
        IsHitTestVisible = false;
        _way = new Glide(
            this, 1, () => {
                _shown = (Between(_from.Box, _goal.Box, _way!.Value), double.Lerp(_from.Round, _goal.Round, _way.Value),
                    _goal.Scale);
                InvalidateVisual();
            }, Pace
        );
        _strength = new Glide(this, 0, InvalidateVisual, Pace);
    }

    /// <summary>Where the outline is, seen from another part of the window.</summary>
    public Rect? BoxIn(Visual other) {
        return _button is null || this.TransformToVisual(other) is not { } place
            ? null
            : _goal.Box.TransformToAABB(place);
    }

    /// <param name="layer">What the button lies on. The outline never slides from one layer to another.</param>
    /// <param name="isStill">Goes there at once.</param>
    public void Show(ActionButton? button, Visual layer, bool isStill) {
        var isJump = isStill || _layer != layer || _strength.Value < 0.05;
        (_button, _layer) = (button, layer);
        if (Goal() is { } goal) Aim(goal, isJump);
        // The buttons on the controller drawing have their own outline, in their own shape. Plain words light up.
        Light(isStill);
    }

    /// <summary>Catches up with a button that was moved.</summary>
    public void Follow(bool isStill) {
        if (Goal() is { } goal && goal != _goal) Aim(goal, isStill);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);
        if (change.Property == PointerFocus.IsAwayProperty) Light(false);
    }

    private void Light(bool isStill) {
        var isLit = _button is { Outline: null, LightsUp: false } && !GetValue(PointerFocus.IsAwayProperty);
        _strength.To(isLit ? 1 : 0, isStill);
    }

    public override void Render(DrawingContext context) {
        if (_strength.Value <= 0 || _shown.Box.Width <= 0) return;
        using var _ = context.PushOpacity(_strength.Value);
        context.DrawRectangle(
            null, new Pen(Tint.Of(this), Weight * _shown.Scale), new RoundedRect(_shown.Box, _shown.Round)
        );
    }

    private void Aim((Rect Box, double Round, double Scale) goal, bool isJump) {
        (_from, _goal) = (isJump ? goal : _shown, goal);
        _shown = _from with { Scale = goal.Scale };
        _way.To(0, true);
        _way.To(1, isJump);
        InvalidateVisual();
    }

    private (Rect Box, double Round, double Scale)? Goal() {
        if (_button is not { IsEffectivelyVisible: true } button ||
            button.TransformToVisual(this) is not { } place) return null;
        var scale = place.M11;
        var size = button.Bounds.Size;
        var round = Math.Min(button.CornerRadius.TopLeft, Math.Min(size.Width, size.Height) / 2);
        return (new Rect(size).TransformToAABB(place).Inflate(Gap * scale), (round + Gap) * scale, scale);
    }

    private static Rect Between(Rect from, Rect to, double part) {
        return new Rect(
            double.Lerp(from.X, to.X, part), double.Lerp(from.Y, to.Y, part), double.Lerp(from.Width, to.Width, part),
            double.Lerp(from.Height, to.Height, part)
        );
    }
}
