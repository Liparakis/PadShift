using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;

namespace PadShift.Lab.Shell;

/// <summary>One short message that goes away by itself.</summary>
internal sealed class ToastView : Border
{
    private static readonly TimeSpan ShownFor = TimeSpan.FromSeconds(1.7);
    private readonly TextBlock _text = new() { FontSize = 18 };
    private readonly DispatcherTimer _timer = new() { Interval = ShownFor };

    public ToastView()
    {
        // Where nothing is, unless the user puts something there.
        (Child, CornerRadius, Padding, Margin) = (_text, new CornerRadius(30), new Thickness(20, 9), new Thickness(40, 12, 0, 0));
        (HorizontalAlignment, VerticalAlignment) = (HorizontalAlignment.Left, VerticalAlignment.Top);
        IsVisible = IsHitTestVisible = false;
        AutomationProperties.SetLiveSetting(_text, AutomationLiveSetting.Polite);
        _timer.Tick += (_, _) => Hide();
    }

    public void Use(Theme theme) => (Background, _text.Foreground) = (theme.Ink, theme.Paper);

    public void Show(string text)
    {
        _text.Text = text;
        IsVisible = true;
        _timer.Stop();
        _timer.Start();
    }

    public void Hide()
    {
        _timer.Stop();
        IsVisible = false;
    }
}
