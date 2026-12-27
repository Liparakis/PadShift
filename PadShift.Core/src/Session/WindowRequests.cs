using PadShift.Core.Actions;

namespace PadShift.Core.Session;

/// <summary>
///     Actions that a button in PadShift's own window asks for. Most are meant for the app behind that window, so it comes
///     to the front first.
/// </summary>
/// <remarks><see cref="Ask" /> is safe from any thread, and only the last one counts. The rest is for the input thread.</remarks>
public sealed class WindowRequests {
    // Long enough for Windows to bring another app to the front.
    private const double Wait = 0.3;
    private Request? _asked;
    private readonly IDesktop _desktop;
    private readonly Action<string> _run;
    private double _due;
    private Request? _waiting;

    internal WindowRequests(IDesktop desktop, Action<string> run) {
        (_desktop, _run) = (desktop, run);
    }

    /// <param name="isForApp">Whether the app behind PadShift has to come to the front for it.</param>
    public void Ask(string action, bool isForApp) {
        Interlocked.Exchange(ref _asked, new Request(action, isForApp));
    }

    /// <summary>A click works without a controller too, but nothing runs while the user stopped PadShift or plays.</summary>
    internal void Update(SessionState state, double now) {
        var asked = Interlocked.Exchange(ref _asked, null);
        if (state is not (SessionState.Running or SessionState.NoController)) {
            _waiting = null;
            return;
        }

        if (asked is not null) {
            (_waiting, _due) = (asked, now);
            if (asked.IsForApp && _desktop.OtherWindows(1) is [var behind, ..]) {
                _desktop.ShowWindow(behind.Id);
                _due += Wait;
            }
        }

        if (_waiting is not { } next || now < _due) return;
        _waiting = null;
        _run(next.Action);
    }

    /// <summary>Whether an action does something to the app in front, and not to the whole computer.</summary>
    public static bool IsForApp(BuiltInAction action) {
        return action.Group is ActionGroup.Basics or ActionGroup.Browser or ActionGroup.Editing ||
               action.Id is BuiltInActions.Minimize or BuiltInActions.Maximize or BuiltInActions.CloseWindow
                   or "padshift:full_screen" or BuiltInActions.AppVolumeUp or BuiltInActions.AppVolumeDown
                   or BuiltInActions.AppMute;
    }

    /// <summary>Whether an action only opens something that is used with the controller.</summary>
    public static bool NeedsController(string action) {
        return action is BuiltInActions.QuickMenu or BuiltInActions.SecondMenu or BuiltInActions.MovementMenu
            or BuiltInActions.OpenWindows or BuiltInActions.Keyboard or BuiltInActions.Dictate
            or BuiltInActions.SelectText;
    }

    private sealed record Request(string Action, bool IsForApp);
}
