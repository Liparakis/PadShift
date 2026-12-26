using PadShift.Core.Input;

namespace PadShift.Core.Session;

/// <summary>
/// Decides whether PadShift may act. Holding View and Menu for one second always works here,
/// because it is read before any layer or model. Holding them on for five seconds asks for the original controls.
/// </summary>
public sealed class SessionGate
{
    private const double HoldSeconds = 1;
    private const double ResetSeconds = 5;
    private const PadButtons StopButtons = PadButtons.View | PadButtons.Menu;

    private bool _stopped;
    private bool _ignoreFullscreen;
    private bool _handled;
    private bool _hasReset;
    private double _heldSince = double.NaN;

    /// <summary>True for the one update in which the user asked for the original controls. PadShift then runs again.</summary>
    public bool WantsReset { get; private set; }

    /// <param name="toggleRequested">True when the keyboard shortcut was used.</param>
    /// <param name="toggled">True when the controller hold completed in this update.</param>
    public SessionState Update(PadState? pad, bool toggleRequested, bool fullscreen, double now, out bool toggled)
    {
        toggled = WantsReset = false;
        if (toggleRequested) _stopped = !_stopped;
        if (!fullscreen) _ignoreFullscreen = false;
        if (pad is not { } reading)
        {
            _heldSince = double.NaN;
            return _stopped ? SessionState.Stopped : SessionState.NoController;
        }

        if ((reading.Buttons & StopButtons) != StopButtons)
        {
            _heldSince = double.NaN;
            _handled = _hasReset = false;
        }
        else if (double.IsNaN(_heldSince)) _heldSince = now;
        else if (!_handled && now - _heldSince >= HoldSeconds)
        {
            _handled = toggled = true;

            // In a full-screen app the gesture wakes PadShift for that app instead of stopping it.
            if (!_stopped && fullscreen && !_ignoreFullscreen) _ignoreFullscreen = true;
            else _stopped = !_stopped;
        }
        else if (!_hasReset && !fullscreen && now - _heldSince >= ResetSeconds)
        {
            // Not in a game, where both buttons may be held for the game.
            _hasReset = WantsReset = true;
            _stopped = false;
        }

        if (_stopped) return SessionState.Stopped;
        return fullscreen && !_ignoreFullscreen ? SessionState.Silent : SessionState.Running;
    }
}
