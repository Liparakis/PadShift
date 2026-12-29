using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace PadShift.Lab.Shell;

/// <summary>One short message that slides in, and goes away by itself.</summary>
internal sealed class ToastView : Border {
    private const double Slide = 16;
    private static readonly TimeSpan ShownFor = TimeSpan.FromSeconds(1.7);

    private readonly Border _dot = new()
        { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), VerticalAlignment = VerticalAlignment.Center };

    private readonly TranslateTransform _offset = new();
    private readonly Glide _shown;
    private readonly TextBlock _text = new SizedText("", 18) { VerticalAlignment = VerticalAlignment.Center };

    private readonly DispatcherTimer _timer = new() { Interval = ShownFor };
    private bool _isStill;

    public ToastView() {
        // Where nothing is, unless the user puts something there.
        (CornerRadius, Padding, Margin) =
            (new CornerRadius(30), new Thickness(18, 9, 20, 9), new Thickness(40, 12, 0, 0));
        Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { _dot, _text } };
        (HorizontalAlignment, VerticalAlignment) = (HorizontalAlignment.Left, VerticalAlignment.Top);
        (BorderThickness, RenderTransform) = (new Thickness(1), _offset);
        IsVisible = IsHitTestVisible = false;
        _shown = new Glide(
            this, 0, () => {
                Opacity = _shown!.Value;
                _offset.Y = (_shown.Value - 1) * Slide;
                if (_shown.Value == 0) IsVisible = false;
            }
        );
        AutomationProperties.SetLiveSetting(_text, AutomationLiveSetting.Polite);
        _timer.Tick += (_, _) => Hide();
    }

    public void Use(Theme theme, bool isStill) {
        // Beside the tabs of the lit pages, not over them.
        HorizontalAlignment = theme.Style.IsLit ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        (Background, BorderBrush, _dot.Background, _text.Foreground, _isStill) =
            (theme.Panel, theme.Line, theme.Accent, theme.Ink, isStill);
    }

    public void Show(string text) {
        _text.Text = text;
        IsVisible = true;
        _shown.To(1, _isStill);
        _timer.Stop();
        _timer.Start();
    }

    public void Hide() {
        _timer.Stop();
        _shown.To(0, _isStill);
    }
}
