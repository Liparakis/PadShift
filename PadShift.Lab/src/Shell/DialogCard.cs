using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;

namespace PadShift.Lab.Shell;

/// <summary>A menu in place of the front page. It comes forward a little when it opens.</summary>
internal sealed class DialogCard : Panel {
    private const double Growth = 0.07;
    private static readonly TimeSpan Pace = TimeSpan.FromMilliseconds(48);
    private readonly ScaleTransform _size = new();

    /// <param name="origin">What it grows from.</param>
    public DialogCard(Control page, string title, Point origin) {
        AutomationProperties.SetName(this, title);
        (RenderTransform, RenderTransformOrigin) = (_size, new RelativePoint(origin, RelativeUnit.Absolute));
        Children.Add(page);
    }

    /// <summary>How far it is open, from 0 to 1.</summary>
    public double Shown { get; private set; } = 1;

    public void Enter(double from, bool isStill) {
        if (isStill) return;
        Glide? glide = null;
        glide = new Glide(this, from, () => Apply(glide!.Value), Pace);
        Apply(from);
        glide.To(1, false);
    }

    private void Apply(double shown) {
        Shown = Opacity = shown;
        _size.ScaleX = _size.ScaleY = 1 - Growth * (1 - shown);
    }
}
