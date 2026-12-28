using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Widgets;

/// <summary>
///     Everything that lies on a drawn controller so that its buttons can be selected: a place to press for each, the
///     light on the selected one, and the eyes. On the controller's own sheet.
/// </summary>
internal sealed class PadSpots : Canvas {
    private readonly EyesView _eyes;
    private readonly PadSelection _selection;
    private readonly ControllerType _type;

    /// <param name="scale">How large the controller is drawn.</param>
    /// <param name="allowed">Those that can be selected now, or null for all.</param>
    /// <param name="hasWholeDPad">Whether the D-pad as a whole can be selected here while that is allowed.</param>
    public PadSpots(
        AppWindow app, HomeScreen home, Theme theme, double scale, IReadOnlySet<PadControl>? allowed,
        bool hasWholeDPad = false
    ) {
        var type = _type = app.Library.Shown;
        (Width, Height) = (ControllerArt.SheetWidth, ControllerArt.SheetHeight);
        (RenderTransform, RenderTransformOrigin) = (new ScaleTransform(scale, scale), RelativePoint.TopLeft);
        var face = ButtonOutline.OfFace(type).Box;
        _eyes = new EyesView(Math.Min(7.5, Math.Min(face.Width / 16, face.Height / 5.5))) {
            IsOpen = IsAwake(app), IsTall = true, IsHitTestVisible = false, Width = face.Width, Height = face.Height
        };
        Place(_eyes, face.X, face.Y);
        Place(_selection = new PadSelection(type, theme), 0, 0);
        var spots = ControllerArt.SpotsOf(type).Where(c => allowed?.Contains(c) != false);
        if (hasWholeDPad && allowed?.Contains(PadControl.DPad) == true) spots = spots.Append(PadControl.DPad);
        foreach (var control in spots) {
            var outline = ButtonOutline.Of(control, type);
            Place(
                new ActionButton(
                    HomeScreen.IdOf(control), ButtonLook.Spot, theme, new Panel(), () => home.Press(control),
                    $"{ButtonNames.Of(control, type)}: {home.Job(control, false)}"
                ) {
                    Outline = outline, HasOwnLight = true, Width = outline.Box.Width, Height = outline.Box.Height,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    VerticalContentAlignment = VerticalAlignment.Stretch
                }, outline.Box.X, outline.Box.Y
            );
        }
    }

    /// <summary>Whether the shown controller does something now. Another one than the connected cannot be
    /// asleep.</summary>
    public static bool IsAwake(AppWindow app) {
        return app.Session.View.State == SessionState.Running || app.Library.Shown != app.Library.Connected;
    }

    public void Show(PadControl? selected, bool isStill) {
        _selection.Show(selected, isStill);
    }

    public void Follow(in PadState reading) {
        _selection.Follow(reading);
    }

    /// <summary>Lets the eyes look at a button, or ahead.</summary>
    public void LookAt(PadControl? control) {
        var art = ControllerArt.Of(_type);
        Vector way = control is { } part && !PadControls.IsTouchpadHalf(part)
            ? art.BoxOf(part).Center - art.Face.Center
            : default;
        _eyes.Look = way == default ? default : way / Math.Max(1, way.Length);
    }

    public void Look(Vector direction) {
        _eyes.Look = direction;
    }

    private void Place(Control control, double x, double y) {
        SetLeft(control, x);
        SetTop(control, y);
        Children.Add(control);
    }
}
