using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace PadShift.Lab.Shell;

/// <summary>A short list below the button that opened it. Pressing beside it closes it.</summary>
internal sealed class DropDown : Canvas {
    private const double Gap = 6, Edge = 16, Slide = 8;
    private static readonly TimeSpan Pace = TimeSpan.FromMilliseconds(48);
    private readonly Border _card;
    private readonly TranslateTransform _shift = new();

    /// <param name="opener">The button, on the sheet.</param>
    /// <param name="scale">How large its text is.</param>
    public DropDown(Screen screen, Theme theme, Rect opener, Size sheet, double scale) {
        // Everything around it catches the pointer, so nothing behind it can be pressed by accident.
        Background = Brushes.Transparent;
        PointerPressed += (_, e) => {
            if (ReferenceEquals(e.Source, this)) screen.Back();
        };
        _card = new Border {
            Width = screen.Width * Math.Max(1, scale), Padding = new Thickness(8), CornerRadius = theme.Round(16),
            Child = screen.Build(),
            Background = new ImmutableSolidColorBrush(theme.Mix(theme.IsDark ? 0.1 : 0)), BorderBrush = theme.Line,
            BorderThickness = new Thickness(1), RenderTransform = _shift,
            BoxShadow = new BoxShadows(new BoxShadow { Blur = 30, OffsetY = 10, Color = Color.FromArgb(140, 0, 0, 0) })
        };
        AutomationProperties.SetName(_card, screen.Title);
        SetLeft(_card, Math.Clamp(opener.X - Edge, Edge, Math.Max(Edge, sheet.Width - _card.Width - Edge)));
        SetTop(_card, opener.Bottom + Gap);
        // How tall it is shows only once it is laid out. That is still before it is drawn.
        _card.SizeChanged += (_, e) => SetTop(
            _card, Math.Clamp(opener.Bottom + Gap, Edge, Math.Max(Edge, sheet.Height - e.NewSize.Height - Edge))
        );
        Children.Add(_card);
    }

    public void Enter(bool isStill) {
        if (isStill) return;
        Glide? glide = null;
        glide = new Glide(this, 0, () => Apply(glide!.Value), Pace);
        Apply(0);
        glide.To(1, false);
    }

    private void Apply(double shown) {
        (_card.Opacity, _shift.Y) = (shown, (shown - 1) * Slide);
    }
}
