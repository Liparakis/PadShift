using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Arrangement;

/// <summary>What is only seen while something is dragged: guide lines, and the action under the pointer.</summary>
internal sealed class DragLayer : Canvas {
    private readonly Line _horizontal = Guide(new Point(0, 0), new Point(DeskLayout.Sheet.Width, 0));
    private readonly Line _vertical = Guide(new Point(0, 0), new Point(0, DeskLayout.Sheet.Height));
    private Border? _ghost;

    public DragLayer() {
        (Width, Height) = (DeskLayout.Sheet.Width, DeskLayout.Sheet.Height);
        IsHitTestVisible = false;
        Children.AddRange([_vertical, _horizontal]);
    }

    public void ShowGuides(Theme theme, double? vertical, double? horizontal) {
        _vertical.Stroke = _horizontal.Stroke = theme.Accent;
        (_vertical.IsVisible, _horizontal.IsVisible) = (vertical is not null, horizontal is not null);
        SetLeft(_vertical, vertical ?? 0);
        SetTop(_horizontal, horizontal ?? 0);
    }

    public void ShowGhost(Theme theme, string text, Point at) {
        if (_ghost is null) {
            _ghost = new Border {
                Background = theme.Accent, CornerRadius = new CornerRadius(20), Padding = new Thickness(16, 8),
                Child = new TextBlock
                    { Text = text, Foreground = theme.OnAccent, FontSize = 17, FontWeight = FontWeight.SemiBold }
            };
            Children.Add(_ghost);
        }

        // Beside the pointer, so what is below it stays visible.
        SetLeft(_ghost, at.X + 16);
        SetTop(_ghost, at.Y + 14);
    }

    public void Clear() {
        _vertical.IsVisible = _horizontal.IsVisible = false;
        if (_ghost is null) return;
        Children.Remove(_ghost);
        _ghost = null;
    }

    private static Line Guide(Point start, Point end) {
        return new Line
            { StartPoint = start, EndPoint = end, StrokeThickness = 1, StrokeDashArray = [4, 4], IsVisible = false };
    }
}
