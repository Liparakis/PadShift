using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using PadShift.Core.Session;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;
using TrayIcon = PadShift.Platform.Windows.Desktop.TrayIcon;

namespace PadShift.Lab.Tray;

/// <summary>Keeps PadShift next to the clock while its window is away. UI thread only.</summary>
/// <remarks>Without an icon, minimizing and closing do what they usually do, so PadShift never runs out of reach.</remarks>
internal sealed class TrayPresence : IDisposable {
    // Windows makes it as small as the taskbar needs.
    private const int PictureSize = 64;
    private readonly AppWindow _app;
    private readonly TrayIcon _icon;
    private readonly Action _quit;
    private bool _hasExplained;
    private TrayMenu? _menu;
    private volatile Tuple<SessionState>? _shown;

    /// <param name="app">An opened window.</param>
    /// <param name="quit">Ends PadShift.</param>
    public TrayPresence(AppWindow app, Action quit) {
        (_app, _quit) = (app, quit);
        _icon = new TrayIcon(app.TryGetPlatformHandle()?.Handle ?? 0);
        _icon.Chosen += app.Reveal;
        _icon.MenuRequested += (x, y) => OpenMenu(new PixelPoint(x, y));
        Win32Properties.AddWndProcHookCallback(app, OnMessage);
        app.StaysInTray = () => _icon.IsShown;
        app.PutAwayInTray += Explain;
        app.Session.ViewChanged += OnSessionChanged;
        ShowState();
    }

    public void Dispose() {
        _app.Session.ViewChanged -= OnSessionChanged;
        _icon.Dispose();
    }

    private nint OnMessage(nint window, uint message, nint wParam, nint lParam, ref bool handled) {
        if (_icon.Handle(message, wParam, lParam)) handled = true;
        return 0;
    }

    // Raised on the input thread, often many times a second.
    private void OnSessionChanged() {
        if (_shown?.Item1 != _app.Session.View.State) Dispatcher.UIThread.Post(ShowState);
    }

    private void ShowState() {
        var state = _app.Session.View.State;
        if (_shown?.Item1 == state) return;
        _shown = Tuple.Create(state);
        _icon.Show(
            TrayPicture.Draw(PictureSize, IsAwake(state)),
            Texts.Of("tray_presence.padshift", ControllerWidget.StatusOf(state))
        );
    }

    private static bool IsAwake(SessionState state) {
        return state == SessionState.Running;
    }

    private void OpenMenu(PixelPoint place) {
        _menu?.Close();
        var state = _app.Session.View.State;
        _menu = new TrayMenu(
            _app.Skin, place, _app.Library.Connected.Name, ControllerWidget.StatusOf(state), IsAwake(state),
            _app.PrefersStillness, _app.Reveal, _quit
        );
        _menu.Show();
    }

    // Once is enough to know where the window went.
    private void Explain() {
        if (_hasExplained) return;
        _hasExplained = true;
        _app.Session.Announce(Texts.Of("tray_presence.padshift_is_still_on_next"));
    }
}
