using Avalonia.Platform;
using Avalonia.Threading;

namespace PadShift.Lab.Overlay;

/// <summary>Keeps one overlay window for each display and redraws them when the session's view changes.</summary>
internal sealed class OverlayController
{
    private readonly OverlayState _state;
    private readonly DispatcherTimer _expiry = new();
    private readonly List<OverlayWindow> _windows = [];
    private int _pending;

    public OverlayController(OverlayState state)
    {
        _state = state;
        _expiry.Tick += (_, _) => Refresh();
    }

    /// <summary>Call when displays are added, removed, or rescaled.</summary>
    public void Rebuild(IReadOnlyList<Screen> screens)
    {
        Close();
        _windows.AddRange(screens.Select(screen => new OverlayWindow(_state, screen)));
        Refresh();
    }

    public void Close()
    {
        foreach (var window in _windows) window.Close();
        _windows.Clear();
    }

    /// <summary>Safe from any thread and never waits. Several changes before the next frame cause one redraw.</summary>
    public void RequestRefresh()
    {
        if (Interlocked.Exchange(ref _pending, 1) == 0) Dispatcher.UIThread.Post(Refresh, DispatcherPriority.Render);
    }

    private void Refresh()
    {
        Interlocked.Exchange(ref _pending, 0);
        _state.Refresh();
        var hasContent = _state.HasContent;
        foreach (var window in _windows) window.Present(hasContent);
        _expiry.Stop();
        if (_state.ExpiresIn is not { } seconds) return;
        _expiry.Interval = TimeSpan.FromSeconds(seconds + 0.01);
        _expiry.Start();
    }
}
