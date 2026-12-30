using System.Numerics;
using System.Runtime.InteropServices;
using PadShift.Core.Geometry;
using PadShift.Core.Session;
using PadShift.Platform.Windows.Discovery;
using PadShift.Platform.Windows.Native;

namespace PadShift.Platform.Windows.Desktop;

/// <summary>The real desktop. Used only from the input thread.</summary>
public sealed class WindowsDesktop : IDesktop, IDisposable {
    private const double SlowCheckInterval = 0.2;
    private const uint AsyncMoveFlags = 0x4000 | 0x0004 | 0x0010;
    private const int CommandMaximize = 3, CommandMinimize = 6, CommandRestore = 9;
    private const double LongestWaitForApp = 0.1;
    private const ushort AltKey = 0x12, EscapeKey = 0x1B, UnassignedKey = 0xE8;
    private const int MostFrontTries = 3, MostRecent = 32;
    private const uint CloseMessage = 0x0010;

    private readonly PrivateFieldWatch _field = new();
    private readonly KnownGames _games = new();

    private readonly InputSender _sender = new();
    private (nint Window, bool Allowed) _access;
    private bool _available = true;
    private double _checkedAt = double.NegativeInfinity;
    private Vector2 _exact;
    private nint _front;
    private volatile bool _isGame;
    private bool? _chosen;
    private volatile IReadOnlyDictionary<string, bool> _restChoices = new Dictionary<string, bool>();
    private readonly List<nint> _recent = new(MostRecent + 1);
    private (nint Window, PixelRect From, PixelRect To, double At) _request;
    private (int X, int Y) _sent = (int.MinValue, 0);
    private (nint Window, int Tries) _wanted;

    /// <summary>The app in front, see <see cref="AppWindows.NameOf" />, or null for PadShift. Input thread
    /// only.</summary>
    internal string? AppInFront { get; private set; }

    /// <summary>False on the lock screen and on elevation prompts, where PadShift must not act.</summary>
    public bool IsAvailable {
        get {
            RunSlowChecks();
            return _available;
        }
    }

    public Vector2 PointerPosition {
        get {
            Win32.GetCursorPos(out var point);

            // Windows only knows whole pixels. The fraction is kept while nothing else moved the
            // pointer. Without it, slow movement would never add up to a pixel.
            return (point.X, point.Y) == _sent ? _exact : new Vector2(point.X, point.Y);
        }
    }

    /// <summary>Whether a game had the focus at the last look. On any thread.</summary>
    public bool WasGameInFront => _isGame;

    /// <summary>The apps for which the user chose whether PadShift rests, by <see cref="AppWindows.NameOf" />. The rest
    /// is up to PadShift. Set from any thread, and replaced as a whole.</summary>
    public IReadOnlyDictionary<string, bool> RestChoices {
        get => _restChoices;
        set => _restChoices = value;
    }

    public bool ShouldRest(bool inGames) {
        RunSlowChecks();
        return _chosen ?? (inGames && _isGame);
    }

    public void MovePointer(Vector2 position) {
        _sender.MovePointer(position);
        Win32.GetCursorPos(out var actual);
        _sent = (actual.X, actual.Y);
        var inside = Math.Abs(actual.X - position.X) <= 1 && Math.Abs(actual.Y - position.Y) <= 1;
        _exact = inside ? position : new Vector2(actual.X, actual.Y);
    }

    public void WatchTextField(bool isTyping) {
        _field.Watch(isTyping);
    }

    public bool IsTextFieldPrivate => _field.IsPrivate;

    public void SetButton(PointerButton button, bool down) {
        _sender.SetButton(button, down);
    }

    public void Scroll(int vertical, int horizontal) {
        _sender.Scroll(vertical, horizontal);
    }

    public void PressKey(DesktopKey key) {
        _sender.PressKey(key, AppInFront);
    }

    public void TypeKey(int scanCode, bool isShifted) {
        _sender.TypeKey(scanCode, isShifted);
    }

    public string? CharacterOf(int scanCode, bool isShifted) {
        return KeyLabels.Of(scanCode, isShifted);
    }

    public void TypeText(string text) {
        _sender.TypeText(text);
    }

    public ActiveWindow? GetActiveWindow() {
        var window = Win32.GetAncestor(Win32.GetForegroundWindow(), Win32.GaRoot);
        if (window == 0 || IsShell(window)) return null;
        if (_access.Window != window) _access = (window, ProcessAccess.CanControl(window));
        if (!_access.Allowed) return null;
        var maximized = (Win32.GetWindowLongPtr(window, Win32.GwlStyle) & Win32.WsMaximize) != 0;
        return new ActiveWindow(window, Win32.FrameBounds(window), maximized);
    }

    public bool IsWindowBusy(long windowId) {
        // An app may refuse a size, so an unchanged window only counts as busy for a moment.
        var window = (nint) windowId;
        return _request.Window == window && _request.From != _request.To &&
               MonotonicClock.Now - _request.At < LongestWaitForApp &&
               Win32.GetWindowRect(window, out var outer) && outer.ToPixelRect() == _request.From;
    }

    // The request is only posted, since waiting would hand the input thread to the app.
    public void SetWindowBounds(long windowId, PixelRect bounds) {
        var window = (nint) windowId;
        if (!Win32.GetWindowRect(window, out var outer)) return;

        // Windows positions the outer rectangle, which has an invisible border around the frame.
        var frame = Win32.FrameBounds(window);
        var target = new PixelRect(
            bounds.Left - (frame.Left - outer.Left), bounds.Top - (frame.Top - outer.Top),
            bounds.Right + (outer.Right - frame.Right), bounds.Bottom + (outer.Bottom - frame.Bottom)
        );
        _request = (window, outer.ToPixelRect(), target, MonotonicClock.Now);
        Win32.SetWindowPos(window, 0, target.Left, target.Top, target.Width, target.Height, AsyncMoveFlags);
    }

    public PixelRect WorkAreaAt(Vector2 point) {
        const uint nearest = 2;
        var monitor = Win32.MonitorFromPoint(new Win32.Point { X = (int) point.X, Y = (int) point.Y }, nearest);
        var info = new Win32.MonitorInfo { Size = Marshal.SizeOf<Win32.MonitorInfo>() };
        return Win32.GetMonitorInfo(monitor, ref info) ? info.Work.ToPixelRect() : default;
    }

    public IReadOnlyList<OpenWindow> OtherWindows(int most) {
        return AppWindows.Others(most, _recent);
    }

    public void ShowWindow(long windowId) {
        var window = (nint) windowId;
        if (!Win32.IsWindow(window)) return;
        if (Win32.IsIconic(window)) Win32.ShowWindowAsync(window, CommandRestore);
        _wanted = (window, MostFrontTries);
        BringToFront();
    }

    public void ToggleMaximized(long windowId) {
        var maximized = (Win32.GetWindowLongPtr((nint) windowId, Win32.GwlStyle) & Win32.WsMaximize) != 0;
        Win32.ShowWindowAsync((nint) windowId, maximized ? CommandRestore : CommandMaximize);
    }

    public void Minimize(long windowId) {
        Win32.ShowWindowAsync((nint) windowId, CommandMinimize);
    }

    // A request, so the app can still ask about unsaved work.
    public void Close(long windowId) {
        Win32.PostMessageW((nint) windowId, CloseMessage, 0, 0);
    }

    public void Dispose() {
        _field.Dispose();
        _sender.Dispose();
    }

    /// <summary>Another app came to the front. Null means PadShift itself. Raised on the input thread.</summary>
    public event Action<string?>? AppInFrontChanged;

    /// <summary>An app came to the front that Windows does not let PadShift control. Raised on the input
    /// thread.</summary>
    public event Action? ProtectedAppInFront;

    /// <summary>Presses a combination such as <c>ctrl+shift+s</c> once. Returns false when it is not one.</summary>
    public bool PressKeys(string combination) {
        if (KeyNames.Parse(combination) is not { } keys) return false;
        _sender.PressKeys(keys);
        return true;
    }

    // Windows only lets a program change what is in front around a press of Alt. The second key keeps Alt from opening
    // a menu.
    // It still refuses now and then, so this asks again shortly after.
    private void BringToFront() {
        if (_wanted.Tries == 0) return;
        if (Win32.GetForegroundWindow() == _wanted.Window) {
            _wanted = default;
            return;
        }

        _wanted.Tries--;
        // The Start menu keeps the front until it is closed.
        if (AppWindows.NameOf(Win32.GetForegroundWindow()) is "startmenuexperiencehost" or "searchhost")
            _sender.PressKeys([EscapeKey]);
        _sender.PressKeys([AltKey, UnassignedKey]);
        Win32.SetForegroundWindow(_wanted.Window);
    }

    private void RunSlowChecks() {
        var now = MonotonicClock.Now;
        if (now - _checkedAt < SlowCheckInterval) return;
        _checkedAt = now;
        _available = ProcessAccess.IsUserDesktopActive();
        if (_available) _sender.RetryRelease();
        if (_available) BringToFront();
        else _wanted = default;
        FollowFront(now);
        _isGame = FindGame();
        _chosen = AppInFront is { } app && _restChoices.TryGetValue(app, out var rests) ? rests : null;
    }

    private void FollowFront(double now) {
        // Nothing is in front for a moment while Windows switches, so the last app still counts.
        var window = Win32.GetForegroundWindow();
        _games.Refresh(now, window != 0 && window != _front);
        if (window == 0 || window == _front) return;
        _front = window;
        Remember(Win32.GetAncestor(window, Win32.GaRootOwner));
        var app = AppWindows.NameOf(window);
        if (app == AppInFront) return;
        AppInFront = app;
        AppInFrontChanged?.Invoke(app);
        if (app is not null && _available && !FindGame() && !ProcessAccess.CanControl(window))
            ProtectedAppInFront?.Invoke();
    }

    private void Remember(nint window) {
        _recent.Remove(window);
        _recent.Insert(0, window);
        if (_recent.Count > MostRecent) _recent.RemoveAt(MostRecent);
    }

    // After FollowFront, which finds out the app.
    private bool FindGame() {
        const int exclusiveFullscreen = 3;
        if (Win32.SHQueryUserNotificationState(out var state) == 0 && state == exclusiveFullscreen) return true;
        var window = Win32.GetForegroundWindow();
        if (window == 0 || AppInFront is not { } app || IsShell(window)) return false;
        Win32.GetWindowThreadProcessId(window, out var process);
        var fillsScreen = FillsScreen(window);
        // The name costs a look at the processes, so only when it can matter.
        return _games.IsGame(app, fillsScreen ? Win32.ProcessName(process) : app, fillsScreen);
    }

    private static bool FillsScreen(nint window) {
        var monitor = new Win32.MonitorInfo
            { Size = Marshal.SizeOf<Win32.MonitorInfo>() };
        if (!Win32.GetMonitorInfo(Win32.MonitorFromWindow(window, 2), ref monitor)) return false;
        if (!Win32.GetWindowRect(window, out var bounds)) return false;
        var covers = bounds.ToPixelRect().Intersect(monitor.Monitor.ToPixelRect()) == monitor.Monitor.ToPixelRect();
        var maximized = (Win32.GetWindowLongPtr(window, Win32.GwlStyle) & Win32.WsMaximize) != 0;
        return covers && !maximized;
    }

    private static bool IsShell(nint window) {
        return window == Win32.GetShellWindow() ||
               Win32.ClassName(window) is "WorkerW" or "Progman" or "Shell_TrayWnd" or "XamlExplorerHostIslandWindow";
    }
}
