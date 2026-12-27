namespace PadShift.Core.Input;

/// <summary>
///     Finds holds and double taps. A button with one of them, or the first button of a combo, is kept back until it is
///     clear what was
///     meant. If it was neither, the press goes on as if it had just happened, so it does its usual job.
/// </summary>
/// <remarks>
///     Every press ends in exactly one of three ways: it runs a gesture, it goes on, or it is dropped because the button
///     belongs to someone else by then. What goes on always gets its release. Input thread only.
/// </remarks>
internal sealed class GestureReader {
    // A tap that goes on late lasts this long, so it is seen as pressed and let go.
    private const double TapSeconds = 0.03;
    private const PadButtons StopButtons = PadButtons.View | PadButtons.Menu;
    private const float PullPress = 0.5f;
    private const float PullRelease = 0.3f;

    // At most one for each control with a gesture.
    private readonly Dictionary<PadControl, Button> _buttons = [];
    private ControlMap? _map;

    /// <param name="mayRun">See <see cref="ControlRemapper.Apply" />.</param>
    /// <param name="started">Gets the actions to run.</param>
    /// <param name="always">See <see cref="ControlRemapper.Apply"/>.</param>
    public PadState Apply(
        in PadState reading,
        ControlMap map,
        GestureTimes times,
        double now,
        bool mayRun,
        bool mayReplace,
        List<string> started,
        string? always = null
    ) {
        if (!ReferenceEquals(_map, map)) {
            if (_map is not null && !map.Equals(_map)) _buttons.Clear();
            _map = map;
        }

        var state = reading;
        for (var i = 0; i < map.GestureControls.Count; i++) {
            var setup = map.GestureControls[i];
            var control = setup.Control;
            if (!_buttons.TryGetValue(control, out var button)) {
                // Down since before it had a gesture, so this press is not one.
                button = new Button { IsDown = IsDown(reading, control, false) };
                button.Phase = button.IsDown ? Phase.Passing : Phase.Up;
                _buttons.Add(control, button);
            }

            var wasDown = button.IsDown;
            button.IsDown = IsDown(reading, control, wasDown);
            var isKept = always is not null &&
                         (setup.Hold == always || setup.DoubleTap == always || map.ActionOf(control) == always);
            var may = mayRun && (mayReplace || isKept || PadControls.IsExtra(control) && setup.IsOwn);
            // Both together stop PadShift, so neither may do anything else. Whoever reads them next must see both.
            if (button.IsDown && control is PadControl.View or PadControl.Menu &&
                (reading.Buttons & StopButtons) == StopButtons) button.Phase = Phase.Passing;
            else Update(setup, button, button.IsDown && !wasDown, times, now, may, started);
            state = Give(
                state, control, button.Phase switch { Phase.Passing => null, Phase.Tapping => true, _ => false }
            );
        }

        return state;
    }

    /// <summary>Whether a control is down. A trigger counts from a half pull until it is almost let go.</summary>
    internal static bool IsDown(in PadState reading, PadControl control, bool wasDown) {
        return control switch {
            PadControl.LeftTrigger => reading.LeftTrigger >= (wasDown ? PullRelease : PullPress),
            PadControl.RightTrigger => reading.RightTrigger >= (wasDown ? PullRelease : PullPress),
            _ => reading.IsDown(control)
        };
    }

    /// <summary>Whether the press of a control has done nothing so far, so it can still begin a combo.</summary>
    /// <param name="isLate">Whether it does nothing until it is let go or held.</param>
    internal bool CanStartCombo(PadControl control, bool isLate) {
        return !_buttons.TryGetValue(control, out var button) ||
               button.Phase is Phase.Up or Phase.Waiting or Phase.Between ||
               (isLate && button.Phase == Phase.Passing);
    }

    /// <summary>The press of a control belongs to a combo now.</summary>
    internal void Spend(PadControl control, double now) {
        if (_buttons.TryGetValue(control, out var button)) (button.Phase, button.Since) = (Phase.Spent, now);
    }

    private void Update(
        in GestureSetup setup,
        Button button,
        bool isPressed,
        GestureTimes times,
        double now,
        bool may,
        List<string> started
    ) {
        if (isPressed) {
            var isSecond = button.Phase == Phase.Between && now - button.Since <= times.DoubleTap;
            Enter(may ? Phase.Waiting : Phase.Passing);
            if (!may) return;
            if (isSecond && setup.DoubleTap is { } twice) Run(twice);
        } else if (!button.IsDown && button.Phase is Phase.Passing or Phase.Spent) Enter(Phase.Up);
        else if (!may) {
            // Another part of PadShift has the buttons now. It must not get a press that began before.
            if (button.Phase == Phase.Waiting) Enter(button.IsDown ? Phase.Spent : Phase.Up);
            else if (button.Phase is Phase.Between or Phase.Tapping) Enter(Phase.Up);
        }

        var passed = now - button.Since;
        switch (button.Phase) {
            case Phase.Waiting when !button.IsDown:
                Enter(setup.DoubleTap is null ? Phase.Tapping : Phase.Between);
                break;
            case Phase.Waiting when setup.Hold is { } hold:
                if (passed >= times.Hold) Run(hold);
                break;
            case Phase.Waiting when passed >= Math.Max(
                setup.IsStarter ? times.Hold : 0, setup.DoubleTap is null ? 0 : times.DoubleTap
            ):
                Enter(Phase.Passing);
                break;
            case Phase.Between when passed > times.DoubleTap:
                Enter(Phase.Tapping);
                break;
            case Phase.Tapping when passed >= TapSeconds:
                Enter(Phase.Up);
                break;
        }

        void Enter(Phase phase) {
            (button.Phase, button.Since) = (phase, now);
        }

        void Run(string action) {
            started.Add(action);
            Enter(Phase.Spent);
        }
    }

    /// <param name="isDown">Null leaves it as it is.</param>
    internal static PadState Give(in PadState state, PadControl control, bool? isDown) {
        if (isDown is not { } down) return state;
        switch (control) {
            case PadControl.LeftTrigger: return state with { LeftTrigger = down ? 1 : 0 };
            case PadControl.RightTrigger: return state with { RightTrigger = down ? 1 : 0 };
        }

        if (PadControls.IsExtra(control)) {
            return state with {
                Extras = down ? state.Extras | PadControls.BitOf(control) : state.Extras & ~PadControls.BitOf(control)
            };
        }

        var button = PadControls.ButtonOf(control);
        return state with { Buttons = down ? state.Buttons | button : state.Buttons & ~button };
    }

    private enum Phase {
        Up,

        /// <summary>Down, and it may still become a gesture.</summary>
        Waiting,

        /// <summary>Down, and it does its usual job.</summary>
        Passing,

        /// <summary>Down, but this press is spent.</summary>
        Spent,

        /// <summary>Let go after a tap that may be the first of two.</summary>
        Between,

        /// <summary>A tap that was kept back goes on now.</summary>
        Tapping
    }

    private sealed class Button {
        public bool IsDown;
        public Phase Phase;
        public double Since;
    }
}
