using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PadShift.Core.Input;

namespace PadShift.Lab.Shell;

/// <summary>A part of the controller up close, with one button lit. Fades out at its edges.</summary>
internal sealed class PadCloseUp : Canvas {
    private const double Zoom = 1.9;
    private const double PadWidth = ControllerArt.SheetWidth * Zoom;

    public PadCloseUp(PadControl control, ControllerType type, Theme theme, Size size) {
        (Width, Height, ClipToBounds, IsHitTestVisible) = (size.Width, size.Height, true, false);
        var middle = ButtonOutline.Of(control, type).Box.Center * Zoom;
        var (left, top) = (size.Width / 2 - middle.X, size.Height / 2 - middle.Y);
        var pad = new PadView(type, theme, PadWidth);
        SetLeft(pad, left);
        SetTop(pad, top - PadView.Headroom * Zoom);
        var light = new PadSelection(type, theme) {
            RenderTransform = new ScaleTransform(Zoom, Zoom), RenderTransformOrigin = RelativePoint.TopLeft
        };
        light.Show(control, true);
        SetLeft(light, left);
        SetTop(light, top);
        Children.AddRange([pad, light]);
        OpacityMask = new RadialGradientBrush {
            RadiusX = new RelativeScalar(0.52, RelativeUnit.Relative),
            RadiusY = new RelativeScalar(0.56, RelativeUnit.Relative),
            GradientStops = [new GradientStop(Colors.Black, 0.45), new GradientStop(Colors.Transparent, 1)]
        };
    }
}
