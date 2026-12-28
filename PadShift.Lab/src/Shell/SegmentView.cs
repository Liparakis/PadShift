using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;

namespace PadShift.Lab.Shell;

/// <summary>A few choices side by side in one capsule. The filled part slides to the choice in use.</summary>
/// <remarks>Kept between builds, so it can slide.</remarks>
internal sealed class SegmentView : Decorator {
    private const double Edge = 3;
    private readonly StackPanel _cells = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(Edge) };
    private readonly Glide _place;
    private double _roundness = 1;
    private bool _isOff;

    static SegmentView() {
        AffectsRender<SegmentView>(Tint.AccentProperty, TextElement.ForegroundProperty);
    }

    /// <param name="use">Called with the index of a choice that is clicked.</param>
    public SegmentView(IReadOnlyList<string> names, int used, Action<int> use) {
        _place = new Glide(this, Math.Max(0, used), InvalidateVisual);
        for (var i = 0; i < names.Count; i++) {
            var at = i;
            var cell = new Border {
                Height = 30, Padding = new Thickness(14, 1, 14, 0), Background = Brushes.Transparent,
                Child = new TextBlock { Text = names[i], FontSize = 17, VerticalAlignment = VerticalAlignment.Center }
            };
            cell.PointerPressed += (_, e) => {
                e.Handled = true;
                use(at);
            };
            _cells.Children.Add(cell);
        }

        Child = _cells;
    }

    /// <param name="used">-1 when none of them is in use.</param>
    public void Show(int used, Theme theme, bool isStill) {
        _isOff = used < 0;
        if (!_isOff) _place.To(used, isStill);
        InvalidateVisual();
        _roundness = theme.Definition.Roundness / 100.0;
        for (var i = 0; i < _cells.Children.Count; i++)
            ((TextBlock) ((Border) _cells.Children[i]).Child!).Foreground = i == used ? theme.OnAccent : theme.Ink;
    }

    public override void Render(DrawingContext context) {
        using (context.PushOpacity(0.12)) {
            context.DrawRectangle(
                TextElement.GetForeground(this), null, new RoundedRect(
                    new Rect(Bounds.Size), Bounds.Height / 2 * _roundness
                )
            );
        }

        if (_isOff) return;
        var (from, to) = (BoxOf((int) Math.Floor(_place.Value)), BoxOf((int) Math.Ceiling(_place.Value)));
        var part = _place.Value - Math.Floor(_place.Value);
        var box = new Rect(
            double.Lerp(from.X, to.X, part), from.Y, double.Lerp(from.Width, to.Width, part), from.Height
        );
        context.DrawRectangle(Tint.Of(this), null, new RoundedRect(box, box.Height / 2 * _roundness));
    }

    protected override Size ArrangeOverride(Size finalSize) {
        InvalidateVisual(); // The cells have their places now.
        return base.ArrangeOverride(finalSize);
    }

    private Rect BoxOf(int choice) {
        return _cells.Children[choice].Bounds.Translate(new Vector(Edge, Edge));
    }
}
