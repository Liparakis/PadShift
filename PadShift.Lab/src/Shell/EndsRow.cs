using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace PadShift.Lab.Shell;

/// <summary>
///     One thing at the left end of a line and one at the right. Where there is no room for both, both get smaller, so
///     they never cover each other.
/// </summary>
internal sealed class EndsRow : Panel {
    private const double Gap = 24;
    private double _part = 1;

    public EndsRow(Control left, Control right) {
        Children.AddRange([left, right]);
    }

    protected override Size MeasureOverride(Size availableSize) {
        foreach (var child in Children) child.Measure(Size.Infinity);
        var needed = Children.Sum(c => c.DesiredSize.Width) + Gap;
        _part = Math.Min(1, availableSize.Width / needed);
        return new Size(
            double.IsInfinity(availableSize.Width) ? needed : availableSize.Width,
            Children.Max(c => c.DesiredSize.Height)
        );
    }

    protected override Size ArrangeOverride(Size finalSize) {
        for (var i = 0; i < Children.Count; i++) {
            var (child, size) = (Children[i], Children[i].DesiredSize);
            child.RenderTransformOrigin = RelativePoint.TopLeft;
            child.RenderTransform = _part < 1 ? new ScaleTransform(_part, _part) : null;
            child.Arrange(
                new Rect(
                    new Point(i == 0 ? 0 : finalSize.Width - size.Width * _part,
                        (finalSize.Height - size.Height * _part) / 2), size
                )
            );
        }

        return finalSize;
    }
}
