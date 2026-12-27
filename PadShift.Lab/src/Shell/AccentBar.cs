using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Media;

namespace PadShift.Lab.Shell;

/// <summary>All accent colors on one line, after a dot for none. The knob has the color it chooses.</summary>
/// <remarks>Kept between builds, so the knob slides.</remarks>
internal sealed class AccentBar : Control {
    /// <summary>Degrees between two choices of the controller.</summary>
    public const int Step = 10;

    private const double Dot = 9, Start = 36, Knob = 12, Thickness = 14;
    private readonly Glide _place;
    private readonly Action<int> _use;
    private int _accent;
    private bool _isHeld;
    private Theme _theme;

    static AccentBar() {
        AffectsRender<AccentBar>(TextElement.ForegroundProperty);
    }

    /// <param name="use">Called once, when the pointer lets go.</param>
    public AccentBar(Theme theme, Action<int> use) {
        (_theme, _accent, _use) = (theme, theme.AccentHue, use);
        (Width, Height) = (300, 30);
        Cursor = new Cursor(StandardCursorType.Hand);
        _place = new Glide(this, _accent, InvalidateVisual);
    }

    public static int Next(int accent, int direction) {
        return accent == AccentColor.Neutral ? direction > 0 ? 0 : accent
            : direction < 0 && accent == 0 ? AccentColor.Neutral
            : Math.Clamp(accent + direction * Step, 0, AccentColor.Hues - 1);
    }

    public void Show(Theme theme, bool isStill) {
        (_theme, _accent) = (theme, theme.AccentHue);
        _place.To(_accent, isStill);
        InvalidateVisual();
    }

    public override void Render(DrawingContext context) {
        var (middle, ink) = (Bounds.Height / 2, TextElement.GetForeground(this));
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        context.DrawEllipse(
            new SolidColorBrush(AccentColor.Of(AccentColor.Neutral, _theme.IsDark)), null, new Point(Knob + 1, middle),
            Dot, Dot
        );
        var colors = new LinearGradientBrush {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative)
        };
        for (var hue = 0; hue <= AccentColor.Hues; hue += 15) {
            colors.GradientStops.Add(
                new GradientStop(AccentColor.Of(hue % AccentColor.Hues, _theme.IsDark), hue / (double) AccentColor.Hues)
            );
        }

        context.DrawRectangle(
            colors, null,
            new RoundedRect(new Rect(Start, middle - Thickness / 2, Bounds.Width - Start, Thickness), Thickness / 2)
        );
        var at = _place.Value < 0 ? double.Lerp(Knob + 1, PlaceOf(0), _place.Value + 1) : PlaceOf(_place.Value);
        context.DrawEllipse(
            new SolidColorBrush(AccentColor.Of(_accent, _theme.IsDark)), new Pen(ink, 3), new Point(at, middle),
            Knob - 1, Knob - 1
        );
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e) {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        e.Handled = _isHeld = true;
        e.Pointer.Capture(this);
        Follow(e.GetPosition(this).X);
    }

    protected override void OnPointerMoved(PointerEventArgs e) {
        base.OnPointerMoved(e);
        if (_isHeld) Follow(e.GetPosition(this).X);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e) {
        if (!_isHeld) return;
        _isHeld = false;
        e.Pointer.Capture(null);
        e.Handled = true;
        if (_accent != _theme.AccentHue) _use(_accent);
    }

    // Interrupted, so nothing was chosen.
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e) {
        if (!_isHeld) return;
        _isHeld = false;
        Show(_theme, false);
    }

    private void Follow(double x) {
        _accent = x < Start - 4
            ? AccentColor.Neutral
            : (int) Math.Clamp(
                (x - Start - Knob) / (Bounds.Width - Start - 2 * Knob) * (AccentColor.Hues - 1), 0, AccentColor.Hues - 1
            );
        _place.To(_accent, true);
        InvalidateVisual();
    }

    private double PlaceOf(double hue) {
        return Start + Knob + hue / (AccentColor.Hues - 1) * (Bounds.Width - Start - 2 * Knob);
    }
}
