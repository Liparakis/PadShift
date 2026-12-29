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
    private const byte LandingOpacity = 46;

    private readonly OverlayCanvas _canvas;
    private readonly PixelRect _display;
    private readonly bool _isOutline;
    private readonly double _scaling;
    private TintWindow? _dim, _landing;
    private bool _frameRequested;

    public OverlayWindow(OverlayState state, Screen screen, OverlayPart part = OverlayPart.Main) {
        var bounds = screen.Bounds;
        _scaling = screen.Scaling;
        _display = new PixelRect(bounds.X, bounds.Y, bounds.Right, bounds.Bottom);
        _isOutline = part is not (OverlayPart.Main or OverlayPart.Message);
        _canvas = new OverlayCanvas(state, _display, part);
        Closed += (_, _) => {
            _dim?.Dispose();
            _landing?.Dispose();
        };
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
            _dim?.Set(0, _display, 0);
            _landing?.Set(0, _display, 0);
            if (IsVisible) Hide();
            _canvas.Forget();
            return;
        }

        // It only grows while it can be seen, so what is already there stays in place. The parts of an outline move with
        // what they show.
        if (!IsVisible || _isOutline) Cover(needed);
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
        if (area == _canvas.Area) return;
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
        var handle = TryGetPlatformHandle()?.Handle ?? 0;
        if (_canvas.Dimming is var dimming && (dimming > 0 || _dim is not null))
            (_dim ??= new TintWindow(false)).Set(dimming, _display, handle);
        if (_canvas.Landing is var landing && (!landing.IsEmpty || _landing is not null))
            (_landing ??= new TintWindow(true)).Set(landing.IsEmpty ? (byte) 0 : LandingOpacity, landing, handle);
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
