using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Tray;

/// <summary>The menu of the tray icon, in the look of PadShift's window. It closes when anything else is used.</summary>
internal sealed class TrayMenu : Window {
    /// <summary>Room around the panel for its shadow.</summary>
    private const double Shade = 18;

    private static readonly TimeSpan Opening = TimeSpan.FromMilliseconds(140);
    private readonly ActionButton[] _choices;
    private readonly PixelPoint _corner;
    private readonly Border _panel;
    private bool _isDone;

    /// <param name="corner">The place on the screen that was clicked.</param>
    /// <param name="controller">The name of the controller, above its status.</param>
    public TrayMenu(
        Theme theme,
        PixelPoint corner,
        string controller,
        string status,
        bool isAwake,
        bool isStill,
        Action show,
        Action quit
    ) {
        _corner = corner;
        Title = Texts.Of("tray_menu.padshift_menu");
        WindowDecorations = WindowDecorations.None;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        Background = Brushes.Transparent;
        (ShowInTaskbar, Topmost, CanResize) = (false, true, false);
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.Manual;
        FontFamily = new FontFamily("Bahnschrift, Segoe UI");
        RequestedThemeVariant = theme.Variant;

        _choices = [
            Choice(theme, "show", Icons.Window, Texts.Of("tray_menu.show_app"), show),
            Choice(theme, "quit", Icons.Power, Texts.Of("common.close"), quit)
        ];
        var texts = new StackPanel {
            Spacing = 1,
            VerticalAlignment = VerticalAlignment.Center,
            Children = {
                new TextBlock { Text = controller, FontSize = 16, FontWeight = FontWeight.SemiBold },
                new TextBlock {
                    Text = status, FontSize = 13, Opacity = Shell.Theme.Quiet, TextWrapping = TextWrapping.Wrap,
                    MaxWidth = 156
                }
            }
        };
        var face = new Border {
            Width = 44,
            Height = 44,
            CornerRadius = new CornerRadius(13),
            Background = new ImmutableSolidColorBrush(theme.Mix(0.13)),
            Child = new EyesView(5) { IsOpen = isAwake }
        };
        var head = new StackPanel {
            Orientation = Orientation.Horizontal, Spacing = 12, Margin = new Thickness(8, 6, 8, 12),
            Children = { face, texts }
        };
        var line = new Border { Height = 1, Background = theme.Line, Margin = new Thickness(8, 0, 8, 6) };
        _panel = new Border {
            Margin = new Thickness(Shade),
            Padding = new Thickness(8),
            MinWidth = 236,
            CornerRadius = new CornerRadius(20),
            Background = new ImmutableSolidColorBrush(theme.Mix(0.04), theme.IsGlass ? 0.93 : 1),
            BorderBrush = theme.Line,
            BorderThickness = new Thickness(1),
            BoxShadow = new BoxShadows(new BoxShadow { Blur = 16, OffsetY = 4, Color = Color.FromArgb(110, 0, 0, 0) }),
            Child = new StackPanel { Spacing = 2, Children = { head, line, _choices[0], _choices[1] } }
        };
        TextElement.SetForeground(_panel, theme.Ink);
        Content = _panel;
        if (!isStill) {
            _panel.Opacity = 0;
            _panel.RenderTransform = new TranslateTransform(0, 8);
            _panel.Transitions = [new DoubleTransition { Property = OpacityProperty, Duration = Opening }];
            ((TranslateTransform) _panel.RenderTransform).Transitions = [
                new DoubleTransition
                    { Property = TranslateTransform.YProperty, Duration = Opening, Easing = new CubicEaseOut() }
            ];
        }

        AddHandler(KeyDownEvent, OnKeyPressed, RoutingStrategies.Tunnel);
        Deactivated += (_, _) => Finish();
        SizeChanged += (_, _) => Place();
        Opened += (_, _) => Appear();
    }

    /// <summary>Where the menu goes: over the clicked place, and always whole on the screen.</summary>
    /// <param name="shade">The empty part around the menu, which may leave the screen.</param>
    public static PixelPoint PlaceFor(PixelPoint corner, PixelSize size, PixelRect area, int shade) {
        var x = corner.X - size.Width / 2;
        var y = corner.Y - size.Height + shade;
        return new PixelPoint(Fit(x, area.X, area.Right - size.Width), Fit(y, area.Y, area.Bottom - size.Height));

        int Fit(int value, int first, int last) {
            return Math.Max(first - shade, Math.Min(value, last + shade));
        }
    }

    private void Appear() {
        Place();
        Activate();
        _choices[0].Focus();
        _panel.Opacity = 1;
        if (_panel.RenderTransform is TranslateTransform shift) shift.Y = 0;
    }

    private void Place() {
        var screen = Screens.ScreenFromPoint(_corner) ?? Screens.Primary;
        if (screen is null) return;
        Position = PlaceFor(
            _corner, PixelSize.FromSize(Bounds.Size, screen.Scaling), screen.WorkingArea, (int) (Shade * screen.Scaling)
        );
    }

    private ActionButton Choice(Theme theme, string id, string icon, string text, Action choose) {
        var content = new StackPanel {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            Children = {
                new IconView(icon, 20),
                new TextBlock { Text = text, FontSize = 16, VerticalAlignment = VerticalAlignment.Center }
            }
        };
        var button = new ActionButton(
            id, ButtonLook.Item, theme, content, () => {
                Finish();
                choose();
            }, text
        );
        button.PointerEntered += (_, _) => button.Focus();
        return button;
    }

    private void OnKeyPressed(object? sender, KeyEventArgs e) {
        if (e.Key == Key.Escape) Finish();
        else if (e.Key is Key.Up or Key.Down) _choices[_choices[0].IsFocused ? 1 : 0].Focus();
        else return;
        e.Handled = true;
    }

    // Closing takes the focus away, which would close it a second time.
    private void Finish() {
        if (_isDone) return;
        _isDone = true;
        Dispatcher.UIThread.Post(Close);
    }
}
