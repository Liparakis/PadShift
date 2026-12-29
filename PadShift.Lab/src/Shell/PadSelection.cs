using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using PadShift.Core.Input;
using PadShift.Lab.Overlay;
using Vector = Avalonia.Vector;

namespace PadShift.Lab.Shell;

/// <summary>Lights up one button of the controller in the accent. Lies over a <see cref="PadView" />, on its
/// sheet.</summary>
/// <remarks>UI thread only.</remarks>
internal sealed class PadSelection : Control {
    // How far the glow reaches beyond the button.
    private const double Reach = 26;
    private readonly ControllerArt _art;
    private readonly Glide _light;
    private readonly Theme _theme;
    private readonly ControllerType _type;
    private PadControl? _control;
    private bool _isDown;
    private Vector _offset;

    public PadSelection(ControllerType type, Theme theme) {
        (_type, _theme, _art) = (type, theme, ControllerArt.Of(type));
        (Width, Height, IsHitTestVisible) = (ControllerArt.SheetWidth, ControllerArt.SheetHeight, false);
        _light = new Glide(this, 0, InvalidateVisual);
    }

    /// <param name="isStill">Lights up at once instead of fading in.</param>
    public void Show(PadControl? control, bool isStill) {
        if (control == _control) return;
        _control = control;
        _light.To(0, true);
        _light.To(control is null ? 0 : 1, isStill);
        InvalidateVisual();
    }

    /// <summary>Keeps the light on a stick that is tilted.</summary>
    public void Follow(in PadState reading) {
        var tilt = _control switch {
            PadControl.LeftStick => reading.LeftStick,
            PadControl.RightStick => reading.RightStick,
            _ => Vector2.Zero
        };
        var offset = new Vector(Math.Round(tilt.X, 2), Math.Round(tilt.Y, 2)) * PadView.StickTravel;
        var isDown = _control is { } control && HomeScreen.IsDown(control, reading);
        if (offset == _offset && isDown == _isDown) return;
        (_offset, _isDown) = (offset, isDown);
        InvalidateVisual();
    }

    public override void Render(DrawingContext context) {
        if (_control is not { } control || _light.Value <= 0) return;
        var outline = ButtonOutline.Of(control, _type);
        using var light = context.PushOpacity(_light.Value);
        using var place = context.PushTransform(Matrix.CreateTranslation(_offset));
        // A place on something larger is only tinted, so what it lies on can still be recognized.
        var isWide = control is PadControl.LeftStick or PadControl.RightStick || PadControls.IsTouchpadHalf(control);
        var box = outline.Box;
        var radius = Math.Max(box.Width, box.Height) / 2 + Reach;
        if (!isWide) context.DrawEllipse(Glow(), null, box.Center, radius, radius);
        var accent = _theme.Highlight;
        // The traced edge of a slanted button is uneven, which shows once it is filled.
        var shape = control is PadControl.A or PadControl.B or PadControl.X or PadControl.Y
            ? new EllipseGeometry(_art.BoxOf(control))
            : outline.Shape;
        context.DrawGeometry(
            new ImmutableSolidColorBrush(accent, isWide ? _isDown ? 0.5 : 0.22 : 1),
            new Pen(new ImmutableSolidColorBrush(Lighter(accent, isWide ? 0 : 0.35)), isWide ? 1.6 : 0.9), shape
        );
        if (_isDown && !isWide)
            context.DrawGeometry(new ImmutableSolidColorBrush(Colors.White, 0.35), null, shape);
        if (!isWide) PadView.DrawSymbol(context, control, _type, _art, Shell.Theme.On(accent), _theme.Style.IsLit);
    }

    private RadialGradientBrush Glow() {
        var accent = _theme.Highlight;
        return new RadialGradientBrush {
            GradientStops = {
                new GradientStop(Color.FromArgb(150, accent.R, accent.G, accent.B), 0.3),
                new GradientStop(Color.FromArgb(46, accent.R, accent.G, accent.B), 0.62),
                new GradientStop(Color.FromArgb(0, accent.R, accent.G, accent.B), 1)
            }
        };
    }

    private static Color Lighter(Color color, double by) {
        return Color.FromRgb(Raise(color.R), Raise(color.G), Raise(color.B));

        byte Raise(byte part) {
            return (byte) (part + (255 - part) * by);
        }
    }
}
