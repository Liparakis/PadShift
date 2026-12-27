using Avalonia.Platform;
using Avalonia.Threading;

namespace PadShift.Lab.Overlay;

/// <summary>Keeps one overlay window for each display and redraws them when the session's view changes.</summary>
internal sealed class OverlayController
{
    private readonly OverlayState _state;
    private readonly DispatcherTimer _expiry = new();
    private readonly List<OverlayWindow> _windows = [];
    private readonly DispatcherTimer _rest = new() { Interval = TimeSpan.FromSeconds(10) };
    private IReadOnlyList<Screen> _screens = [];
    private int _pending;

    public OverlayController(OverlayState state)
    {
        _state = state;
        _expiry.Tick += (_, _) => Refresh();
        // A hidden window keeps everything that was drawn in it, which is up to 40 MB. Collecting then gives it back to Windows.
        _rest.Tick += (_, _) =>
        {
            Close();
            OverlayPalette.ForgetLabels();
            GC.Collect(2, GCCollectionMode.Aggressive, true, true);
        };
    }

    /// <summary>Call when displays are added, removed, or rescaled.</summary>
    public void Rebuild(IReadOnlyList<Screen> screens)
    {
        Close();
        _screens = screens;
        Refresh();
    }

    public void Close()
    {
        _rest.Stop();
        foreach (var window in _windows) window.Close();
        _windows.Clear();
    }

    /// <summary>Gives memory back in a while, unless something is shown before.</summary>
    public void RestSoon()
    {
        _rest.Stop();
        _rest.Start();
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
        if (hasContent)
        {
            _rest.Stop();
            if (_windows.Count == 0) _windows.AddRange(_screens.Select(screen => new OverlayWindow(_state, screen)));
        }
        else if (_windows.Count > 0 && !_rest.IsEnabled) _rest.Start();

        foreach (var window in _windows) window.Present(hasContent);
        _expiry.Stop();
        if (_state.ExpiresIn is not { } seconds) return;
        _expiry.Interval = TimeSpan.FromSeconds(seconds + 0.01);
        _expiry.Start();
    }
}
