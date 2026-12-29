using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Media;
using PadShift.Core.Settings;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Widgets;

/// <summary>A value on a line, with a mark at its default. The knob stays under the pointer, and a double click resets
/// it.</summary>
/// <remarks>Kept between builds, so it slides to a new value instead of jumping there.</remarks>
internal sealed class ValueSlider : Control {
    // Room for the knob at both ends of the line, and for the number after it.
    private const double Inset = 9;
    private const double RoomForNumber = 76;
    private const double NumberSize = 15;

    private const double Thickness = 10;

    // Taking hold this close to the knob does not move it.
    private const double Reach = 10;
    private readonly Glide _grip;
    private readonly bool _isPercent;
    private readonly Parameter _parameter;
    private readonly Glide _slide;

    // The value before the pointer took hold, and how far from the knob's middle it did.
    private (double Value, double Offset)? _grabbed;
    private double _pressedAt;

    private double _value;

    static ValueSlider() {
        AffectsRender<ValueSlider>(TextElement.ForegroundProperty, Tint.AccentProperty, TextScale.FactorProperty);
    }

    /// <param name="isPercent">Shows a factor such as 0.35 as 35 %.</param>
    public ValueSlider(Parameter parameter, double value, bool isPercent) {
        (_parameter, _value, _isPercent) = (parameter, value, isPercent);
        Cursor = new Cursor(StandardCursorType.SizeWestEast);
        _grip = new Glide(this, 0, InvalidateVisual);
        _slide = new Glide(
            this, PartOf(value), () => {
                InvalidateVisual();
                Slid?.Invoke();
            }
        );
    }

    /// <summary>Whether the pointer moved while it had hold of the knob, and did not only press.</summary>
    public bool WasDragged { get; private set; }

    /// <summary>The value the knob is at right now, which may still be on its way.</summary>
    public double Shown => _parameter.Minimum + _slide.Value * (_parameter.Maximum - _parameter.Minimum);

    /// <summary>Says a value in words instead of its number.</summary>
    public Func<double, string>? Words { get; init; }

    // Without words there is nothing to leave room for.
    private double NumberWidth => Words?.Invoke(_parameter.Maximum) == "" ? 0 : RoomForNumber * TextScale.Of(this);

    public string Reading => Words is not null
        ? Words(_value)
        : string.Create(
            CultureInfo.InvariantCulture,
            $"{(_isPercent ? _value * 100 : _value):0.##} {(_isPercent ? "%" : _parameter.Unit)}"
        ).TrimEnd();

    /// <summary>Raised for every step while the knob slides, before anything is changed.</summary>
    public event Action? Slid;

    /// <summary>Raised once, when the pointer lets go.</summary>
    public event Action<double>? Moved;

    /// <param name="isHeld">True while the controller has hold of it.</param>
    public void Set(double value, bool isHeld, bool atOnce) {
        _value = value;
        _slide.To(PartOf(value), atOnce);
        _grip.To(isHeld ? 1 : 0, atOnce);
        InvalidateVisual();
    }

    public override void Render(DrawingContext context) {
        var (ink, accent) = (TextElement.GetForeground(this), Tint.Of(this));
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        var middle = Bounds.Height / 2;
        var knob = new Point(PlaceOf(_slide.Value), middle);
        var standard = PlaceOf(PartOf(_parameter.Default));
        using (context.PushOpacity(0.16))
            context.DrawLine(LineOf(ink), new Point(Inset, middle), new Point(PlaceOf(1), middle));
        using (context.PushOpacity(0.6)) {
            context.DrawLine(
                new Pen(ink, 1.5, lineCap: PenLineCap.Round), new Point(standard, middle - 9),
                new Point(standard, middle + 9)
            );
        }

        context.DrawLine(LineOf(accent), new Point(Inset, middle), knob);
        using (context.PushOpacity(0.35 * _grip.Value)) context.DrawEllipse(accent, null, knob, 13, 13);
        context.DrawEllipse(ink, null, knob, 7.5, 7.5);

        var typeface = new Typeface(TextElement.GetFontFamily(this), weight: FontWeight.SemiBold);
        var number = new FormattedText(
            Reading, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface,
            NumberSize * TextScale.Of(this), ink
        );
        context.DrawText(number, new Point(Bounds.Width - number.Width, middle - number.Height / 2));
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e) {
        var at = e.GetPosition(this).X;
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || at > PlaceOf(1) + Reach) return;
        e.Handled = true;
        (_pressedAt, WasDragged) = (at, false);
        if (e.ClickCount == 2) {
            Moved?.Invoke(_parameter.Default);
            return;
        }

        e.Pointer.Capture(this);
        var offset = at - PlaceOf(PartOf(_value));
        _grabbed = (_value, Math.Abs(offset) <= Reach ? offset : 0);
        _grip.To(1, false);
        Follow(at);
    }

    protected override void OnPointerMoved(PointerEventArgs e) {
        base.OnPointerMoved(e);
        if (_grabbed is null) return;
        var at = e.GetPosition(this).X;
        WasDragged |= Math.Abs(at - _pressedAt) > 4;
        Follow(at);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e) {
        if (_grabbed is not { } grabbed) return;
        _grabbed = null;
        e.Pointer.Capture(null);
        e.Handled = true;
        _grip.To(0, false);
        if (_value != grabbed.Value) Moved?.Invoke(_value);
    }

    // Interrupted, so nothing was chosen.
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e) {
        if (_grabbed is not { } grabbed) return;
        _grabbed = null;
        Set(grabbed.Value, false, false);
    }

    // At once, since a knob that eases behind the pointer feels loose.
    private void Follow(double at) {
        var part = Math.Clamp((at - _grabbed!.Value.Offset - Inset) / (PlaceOf(1) - Inset), 0, 1);
        var steps = Math.Round(part * (_parameter.Maximum - _parameter.Minimum) / _parameter.Step);
        _value = Math.Min(_parameter.Maximum, Math.Round(_parameter.Minimum + steps * _parameter.Step, 6));
        _slide.To(PartOf(_value), true);
        InvalidateVisual();
    }

    private double PlaceOf(double part) {
        return Inset + part * (Bounds.Width - NumberWidth - 2 * Inset);
    }

    private static Pen LineOf(IBrush? ink) {
        return new Pen(ink, Thickness, lineCap: PenLineCap.Round);
    }

    private double PartOf(double value) {
        return (value - _parameter.Minimum) / (_parameter.Maximum - _parameter.Minimum);
    }
}
