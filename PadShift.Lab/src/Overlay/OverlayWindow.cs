using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using PadShift.Platform.Windows.Desktop;
using PixelRect = PadShift.Core.Geometry.PixelRect;

namespace PadShift.Lab.Overlay;

/// <summary>
///     A transparent window over the part of one display that shows something. Clicks pass through it. Hidden while
///     there is nothing to show.
/// </summary>
internal sealed class OverlayWindow : Window {
    private readonly OverlayCanvas _canvas;
    private readonly PixelRect _display;
    private readonly double _scaling;
    private DimWindow? _dim;
    private bool _frameRequested;

    public OverlayWindow(OverlayState state, Screen screen) {
        var bounds = screen.Bounds;
        _scaling = screen.Scaling;
        _display = new PixelRect(bounds.X, bounds.Y, bounds.Right, bounds.Bottom);
        _canvas = new OverlayCanvas(state, _display);
        Closed += (_, _) => _dim?.Dispose();
        Title = "PadShift overlay";
        Content = _canvas;
        WindowDecorations = WindowDecorations.None;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        CanResize = false;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
    }

    public void Present(bool hasContent) {
        var needed = hasContent ? _canvas.Needed() : default;
        if (needed.IsEmpty) {
            _dim?.Set(0, 0);
            if (IsVisible) Hide();
            _canvas.Forget();
            return;
        }

        // It only grows while it can be seen, so what is already there stays in place.
        if (!IsVisible) Cover(needed);
        else if (needed.Intersect(_canvas.Area) != needed) Cover(Around(needed, _canvas.Area));
        if (!IsVisible) {
            Show();
            var handle = TryGetPlatformHandle()?.Handle ?? 0;
            PassiveWindow.MakeClickThrough(handle);
            PassiveWindow.BringToTop(handle);
        }

        Redraw();
    }

    private void Cover(PixelRect area) {
        _canvas.Area = area;
        Position = new PixelPoint(area.Left, area.Top);
        Width = area.Width / _scaling;
        Height = area.Height / _scaling;
    }

    private static PixelRect Around(PixelRect a, PixelRect b) {
        return new PixelRect(
            Math.Min(a.Left, b.Left), Math.Min(a.Top, b.Top), Math.Max(a.Right, b.Right), Math.Max(a.Bottom, b.Bottom)
        );
    }

    private void Redraw() {
        _canvas.Redraw();
        if (_canvas.Dimming is var dimming && (dimming > 0 || _dim is not null))
            (_dim ??= new DimWindow(_display)).Set(dimming, TryGetPlatformHandle()?.Handle ?? 0);
        if (_frameRequested) return;
        _frameRequested = true;

        // Frames continue only while the highlight moves. A still overlay draws nothing.
        RequestAnimationFrame(_ => {
                _frameRequested = false;
                if (IsVisible && _canvas.IsMoving) Redraw();
            }
        );
    }
}
