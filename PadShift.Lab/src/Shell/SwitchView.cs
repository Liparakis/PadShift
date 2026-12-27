using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace PadShift.Lab.Shell;

/// <summary>A switch. The knob's side and the filling both show the state.</summary>
/// <remarks>Kept between builds, so the knob slides across.</remarks>
internal sealed class SwitchView : Control {
    private readonly Glide _knob;

    static SwitchView() {
        AffectsRender<SwitchView>(TextElement.ForegroundProperty, Tint.AccentProperty);
    }

    public SwitchView(bool isOn) {
        (Width, Height) = (44, 26);
        _knob = new Glide(this, isOn ? 1 : 0, InvalidateVisual);
    }

    public void Set(bool isOn, bool isStill) {
        _knob.To(isOn ? 1 : 0, isStill);
    }

    public override void Render(DrawingContext context) {
        var (ink, on) = (TextElement.GetForeground(this), _knob.Value);
        var track = new RoundedRect(new Rect(0, 0, Width, Height), Height / 2);
        var knob = new Point(double.Lerp(13, Width - 13, on), Height / 2);
        using (context.PushOpacity(0.22 * (1 - on))) context.DrawRectangle(ink, null, track);
        using (context.PushOpacity(on)) context.DrawRectangle(Tint.Of(this), null, track);
        using (context.PushOpacity(1 - on)) context.DrawEllipse(ink, null, knob, 8, 8);
        using (context.PushOpacity(on)) context.DrawEllipse(Tint.On(this), null, knob, 8, 8);
    }
}
