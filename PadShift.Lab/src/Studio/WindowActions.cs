using PadShift.Core.Actions;
using PadShift.Core.Session;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Studio;

/// <summary>Does what a button of the user's own in this window is for.</summary>
internal static class WindowActions {
    public static void Run(AppWindow app, string action) {
        var own = app.Actions.Find(action);
        var builtIn = BuiltInActions.Find(action);
        var state = app.Session.View.State;
        if (own is null && builtIn is null) app.Toast(Texts.Of("lab_host.this_action_is_not_on"));
        else if (state == SessionState.Stopped) app.Toast(Texts.Of("own_button.padshift_is_paused"));
        else if (state == SessionState.NoController &&
                 (own?.Kind == ActionKind.Sequence || WindowRequests.NeedsController(action)))
            app.Toast(Texts.Of("own_button.needs_a_controller"));
        else
            app.Session.FromWindow.Ask(
                action, own?.Kind == ActionKind.Keys || (builtIn is not null && WindowRequests.IsForApp(builtIn))
            );
    }
}
