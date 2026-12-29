using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Storage;

namespace PadShift.Lab.Shell;

/// <summary>
///     Everything below the title bar. It decides how large one step of a page is and how much room a page has, from
///     the window and from what the user wants. Pages lay themselves out in that room.
/// </summary>
/// <remarks>
///     UI thread only. A page is built again when its room changes, and never while the window stays as it is.
/// </remarks>
internal sealed class WindowSheet : Decorator {
    private readonly Window _window;
    private readonly ViewShelf _shelf;
    private readonly Panel _layers;
    private readonly Panel _front;
    private readonly FixedPage _fixed = new();
    private readonly ScaleTransform _scale = new();
    private readonly Action _draw;
    private bool _isWaiting;
    private Size _drawn;

    /// <param name="over">What lies over the front page.</param>
    /// <param name="draw">Builds the page again.</param>
    public WindowSheet(Window window, Desk desk, ViewShelf shelf, Action draw, params Control[] over) {
        (_window, _shelf, _draw, View) = (window, shelf, draw, shelf.View);
        _front = new Panel { Children = { desk.Sheet, desk.Drag } };
        _layers = new Panel { Children = { _fixed } };
        _layers.Children.AddRange(over);
        (Child, _layers.RenderTransform, _layers.RenderTransformOrigin) = (_layers, _scale, RelativePoint.TopLeft);
        (Margin, ClipToBounds) = (new Thickness(0, AppWindow.TitleBarHeight, 0, 0), false);
        window.SizeChanged += (_, _) => Fit();
        Fit();
    }

    /// <summary>What the user wants.</summary>
    public ViewSize View { get; private set; }

    /// <summary>How much fits below the title bar, in steps of a page.</summary>
    public Size Room { get; private set; }

    /// <summary>How large one step of a page is.</summary>
    public double Scale { get; private set; } = 1;

    /// <summary>How much larger than a step a page is that cannot adapt.</summary>
    public double FixedScale { get; private set; } = 1;

    /// <summary>Uses another size at once, and remembers it.</summary>
    public void Use(ViewSize view) {
        View = view;
        _shelf.Keep(view);
        Fit();
        _draw();
    }

    /// <summary>Puts the front page in its place.</summary>
    /// <param name="adapts">Whether it lays itself out in the room there is.</param>
    /// <param name="isShown">False while a page lies over it.</param>
    public void ShowFront(bool adapts, bool isShown) {
        _drawn = Room;
        _fixed.IsVisible = isShown;
        _fixed.Show(_front, adapts ? Room : ViewSize.Sheet, adapts ? 1 : FixedScale, Room);
        TextScale.Use(_front, adapts ? View.TextFactor : 1);
    }

    /// <summary>All of the window with its title bar, seen from a page.</summary>
    /// <param name="page">How large that page is.</param>
    public Rect WindowAround(Size page) {
        var (scale, bar) = (ScaleOf(page), BarOver(page));
        var (width, height) = (
            Math.Max(page.Width, Room.Width * Scale / scale), Math.Max(page.Height, Room.Height * Scale / scale)
        );
        return new Rect((page.Width - width) / 2, (page.Height - height) / 2 - bar, width, height + bar);
    }

    /// <summary>How high the title bar is, seen from a page.</summary>
    public double BarOver(Size page) {
        return AppWindow.TitleBarHeight / ScaleOf(page);
    }

    private double ScaleOf(Size page) {
        return Scale * (page == Room ? 1 : FixedScale);
    }

    protected override Size MeasureOverride(Size availableSize) {
        _layers.Measure(Room);
        return default;
    }

    protected override Size ArrangeOverride(Size finalSize) {
        _layers.Arrange(new Rect(Room));
        return finalSize;
    }

    private void Fit() {
        var window = _window.ClientSize is { Width: > 0, Height: > 0 } now
            ? now
            : new Size(_window.Width, _window.Height);
        var room = new Size(window.Width, Math.Max(1, window.Height - AppWindow.TitleBarHeight));
        (Scale, FixedScale) = (View.ScaleIn(room), View.FixedScaleIn(room));
        Room = new Size(Math.Round(room.Width / Scale, 1), Math.Round(room.Height / Scale, 1));
        _scale.ScaleX = _scale.ScaleY = Scale;
        TextScale.Use(_layers, View.TextFactor);
        InvalidateMeasure();
        InvalidateArrange();
        // Once for many steps of a resize. The same shape has the same room, so then nothing is built again.
        if (Room == _drawn || _isWaiting) return;
        _isWaiting = true;
        Dispatcher.UIThread.Post(() => {
                _isWaiting = false;
                if (Room != _drawn) _draw();
                _drawn = Room;
            }, DispatcherPriority.Background
        );
    }
}
