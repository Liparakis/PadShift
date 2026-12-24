using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using PadShift.Core.Geometry;
using PadShift.Platform.Windows.Desktop;

namespace PadShift.Lab.Overlay;

/// <summary>A transparent window over one display. Clicks pass through it. Hidden while there is nothing to show.</summary>
internal sealed class OverlayWindow : Window
{
    private readonly OverlayCanvas _canvas;
    private bool _frameRequested;

    public OverlayWindow(OverlayState state, Screen screen)
    {
        var bounds = screen.Bounds;
        _canvas = new OverlayCanvas(state, new PixelRect(bounds.X, bounds.Y, bounds.Right, bounds.Bottom));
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
        Position = bounds.Position;
        Width = bounds.Width / screen.Scaling;
        Height = bounds.Height / screen.Scaling;
    }

    public void Present(bool hasContent)
    {
        if (!hasContent)
        {
            if (IsVisible) Hide();
            _canvas.Forget();
            return;
        }

        if (!IsVisible)
        {
            Show();
            var handle = TryGetPlatformHandle()?.Handle ?? 0;
            PassiveWindow.MakeClickThrough(handle);
            PassiveWindow.BringToTop(handle);
        }

        Redraw();
    }

    private void Redraw()
    {
        _canvas.Redraw();
        if (_frameRequested) return;
        _frameRequested = true;

        // Frames continue only while the highlight moves. A still overlay draws nothing.
        RequestAnimationFrame(_ =>
        {
            _frameRequested = false;
            if (IsVisible && _canvas.IsMoving) Redraw();
        });
    }
}
