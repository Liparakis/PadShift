using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace PadShift.Lab.Shell;

/// <summary>A switch, drawn in the color of the text around it. The knob's side and the filling both show the state.</summary>
internal sealed class SwitchView : Control
{
    private readonly bool _isOn;

    static SwitchView() => AffectsRender<SwitchView>(TextElement.ForegroundProperty);

    public SwitchView(bool isOn) => (_isOn, Width, Height) = (isOn, 44, 24);

    public override void Render(DrawingContext context)
    {
        var ink = TextElement.GetForeground(this);
        var knob = new Point(_isOn ? Width - 12 : 12, 12);
        using (context.PushOpacity(_isOn ? 1 : 0.6)) context.DrawRectangle(null, new Pen(ink, 2), new RoundedRect(new Rect(1, 1, Width - 2, Height - 2), 11));
        using (context.PushOpacity(_isOn ? 0.35 : 0)) context.DrawRectangle(ink, null, new RoundedRect(new Rect(1, 1, Width - 2, Height - 2), 11));
        using (context.PushOpacity(_isOn ? 1 : 0.6)) context.DrawEllipse(ink, null, knob, 7, 7);
    }
}
