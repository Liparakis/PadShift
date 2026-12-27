using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using PadShift.Core.Input;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>The user's controller beside a list. It follows the real one, and shows what the focused row does.</summary>
internal sealed class PadPreview : Viewbox {
    private const double PadWidth = 620;
    private const double ShakeMs = 420;
    private const double LargestShake = 12;

    private readonly Canvas _sheet = new() { Width = PadWidth };
    private readonly TranslateTransform _shift = new();
    private PadButtons _lit;
    private PadView? _pad;
    private long _shakeStart;
    private double _strength;

    public PadPreview() {
        Child = _sheet;
        _sheet.RenderTransform = _shift;
    }

    /// <param name="isAwake">Whether the eyes are open.</param>
    /// <param name="lit">The buttons to light up while the rest fades. None shows all of them as usual.</param>
    public void Show(ControllerType type, Theme theme, bool isAwake, params IReadOnlyCollection<PadControl> lit) {
        _lit = lit.Aggregate(PadButtons.None, (all, control) => all | PadControls.ButtonOf(control));
        var face = ButtonOutline.OfFace(type).Box;
        _pad = new PadView(type, theme, PadWidth)
            { IsAwake = isAwake, Clear = lit.Count > 0 ? lit : null, Reading = new PadState { Buttons = _lit } };
        var eyes = new EyesView(Math.Min(9, Math.Min(face.Width / 14, face.Height / 5)))
            { IsOpen = isAwake, Width = face.Width, Height = face.Height };
        TextElement.SetForeground(eyes, theme.Ink);
        Canvas.SetLeft(eyes, face.X);
        Canvas.SetTop(eyes, face.Y + PadView.Headroom);
        _sheet.Height = _pad.Height;
        _sheet.Children.Clear();
        _sheet.Children.AddRange([_pad, eyes]);
    }

    /// <summary>Shakes it once, as strongly as the real one.</summary>
    public void Shake(double strength) {
        (_strength, _shakeStart) = (strength, Environment.TickCount64);
    }

    public void Live(in PadState reading) {
        if (_pad is not null) _pad.Reading = reading with { Buttons = reading.Buttons | _lit };
        if (_strength <= 0) return;
        var part = (Environment.TickCount64 - _shakeStart) / ShakeMs;
        if (part >= 1) _strength = 0;
        _shift.X = part >= 1 ? 0 : Math.Sin(part * Math.Tau * 9) * (1 - part) * _strength * LargestShake;
    }
}
