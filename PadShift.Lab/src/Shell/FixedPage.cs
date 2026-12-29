using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace PadShift.Lab.Shell;

/// <summary>
///     Holds a page whose parts have fixed places. It is enlarged as a whole, and scrolls once it is larger than the
///     window, so nothing on it can be cut off.
/// </summary>
internal sealed class FixedPage : Panel {
    private readonly ScrollViewer _scroll = new() {
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto
    };

    private readonly LayoutTransformControl _zoom = new() {
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        ClipToBounds = false
    };

    public FixedPage() {
        // It is larger as a whole, so its text must not grow again inside its places.
        TextScale.Use(_zoom, 1);
    }

    /// <param name="scale">How much larger than its own size it is shown.</param>
    /// <param name="room">What there is for it.</param>
    public void Show(Control page, Size size, double scale, Size room) {
        if (_zoom.Child != page) _zoom.Child = page;
        if (_zoom.LayoutTransform is not ScaleTransform { ScaleX: var now } || now != scale)
            _zoom.LayoutTransform = new ScaleTransform(scale, scale);
        // Less than a pixel is only rounding.
        var isLarger = size.Width * scale > room.Width + 1 || size.Height * scale > room.Height + 1;
        Control wanted = isLarger ? _scroll : _zoom;
        if (Children is [var shown] && shown == wanted) return;
        Children.Clear();
        _scroll.Content = null;
        if (isLarger) _scroll.Content = _zoom;
        Children.Add(wanted);
    }

    public void Clear() {
        _zoom.Child = null;
    }
}
