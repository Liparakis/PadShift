namespace PadShift.Core.Input;

/// <summary>
/// Finds holds, double taps, and pairs of buttons. A button with a gesture is kept back until it is clear what was
/// meant. If it was no gesture, the press goes on as if it had just happened, so it does its usual job.
/// </summary>
/// <remarks>
/// Every press ends in exactly one of three ways: it runs a gesture, it goes on, or it is dropped because the button
/// belongs to someone else by then. What goes on always gets its release. Input thread only.
/// </remarks>
internal sealed class GestureReader
{
    // A tap that goes on late lasts this long, so it is seen as pressed and let go.
    private const double TapSeconds = 0.03;
    private const float PullPress = 0.5f;
    private const float PullRelease = 0.3f;

    private enum Phase
    {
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
        Tapping,
    }

    private sealed class Button
    {
        public Phase Phase;
        public double Since;
        public bool IsDown;
    }

    // At most one for each control with a gesture.
    private readonly Dictionary<PadControl, Button> _buttons = [];
    private ControlMap? _map;

    /// <param name="mayRun">See <see cref="ControlRemapper.Apply"/>.</param>
    /// <param name="started">Gets the actions to run.</param>
    public PadState Apply(in PadState reading, ControlMap map, GestureTimes times, double now, bool mayRun, bool mayReplace, List<string> started)
    {
        if (!ReferenceEquals(_map, map))
        {
            if (_map is not null && !map.Equals(_map)) _buttons.Clear();
            _map = map;
        }

        var state = reading;
        for (var i = 0; i < map.GestureControls.Count; i++)
        {
            var setup = map.GestureControls[i];
            var control = setup.Control;
            var pull = control switch { PadControl.LeftTrigger => reading.LeftTrigger, PadControl.RightTrigger => reading.RightTrigger, _ => 0 };
            if (!_buttons.TryGetValue(control, out var button))
            {
                // Down since before it had a gesture, so this press is not one.
                button = new Button { IsDown = reading.IsDown(control) || pull >= PullPress };
                button.Phase = button.IsDown ? Phase.Passing : Phase.Up;
                _buttons.Add(control, button);
            }

            var wasDown = button.IsDown;
            button.IsDown = reading.IsDown(control) || pull >= (wasDown ? PullRelease : PullPress);
            var may = PadControls.IsExtra(control) && setup.IsOwn ? mayRun : mayRun && mayReplace;
            Update(setup, button, button.IsDown && !wasDown, map, times, now, may, started);
            state = Give(state, control, button.Phase switch { Phase.Passing => null, Phase.Tapping => true, _ => false });
        }

        return state;
    }

    private void Update(in GestureSetup setup, Button button, bool isPressed, ControlMap map, GestureTimes times, double now, bool may, List<string> started)
    {
        if (isPressed)
        {
            var isSecond = button.Phase == Phase.Between && now - button.Since <= times.DoubleTap;
            Enter(may ? Phase.Waiting : Phase.Passing);
            if (!may) return;
            if (isSecond && setup.DoubleTap is { } twice) Run(twice);
            else if (setup.IsPaired) FindPair(setup.Control);
        }
        else if (!button.IsDown && button.Phase is Phase.Passing or Phase.Spent) Enter(Phase.Up);
        else if (!may)
        {
            // Another part of PadShift has the buttons now. It must not get a press that began before.
            if (button.Phase == Phase.Waiting) Enter(button.IsDown ? Phase.Spent : Phase.Up);
            else if (button.Phase is Phase.Between or Phase.Tapping) Enter(Phase.Up);
        }

        var passed = now - button.Since;
        switch (button.Phase)
        {
            case Phase.Waiting when !button.IsDown:
                Enter(setup.DoubleTap is null ? Phase.Tapping : Phase.Between);
                break;
            case Phase.Waiting when setup.Hold is { } hold:
                if (passed >= times.Hold) Run(hold);
                break;
            case Phase.Waiting when passed >= Math.Max(setup.IsPaired ? times.Together : 0, setup.DoubleTap is null ? 0 : times.DoubleTap):
                Enter(Phase.Passing);
                break;
            case Phase.Between when passed > times.DoubleTap:
                Enter(Phase.Tapping);
                break;
            case Phase.Tapping when passed >= TapSeconds:
                Enter(Phase.Up);
                break;
        }

        void Enter(Phase phase) => (button.Phase, button.Since) = (phase, now);

        void Run(string action)
        {
            started.Add(action);
            Enter(Phase.Spent);
        }

        void FindPair(PadControl control)
        {
            for (var i = 0; i < map.Gestures.Count; i++)
            {
                var (gesture, action) = map.Gestures[i];
                if (gesture.Kind != GestureKind.Together || !gesture.Uses(control)) continue;
                var other = gesture.Control == control ? gesture.With!.Value : gesture.Control;
                if (!_buttons.TryGetValue(other, out var partner) || partner.Phase != Phase.Waiting || now - partner.Since > times.Together) continue;
                Run(action);
                (partner.Phase, partner.Since) = (Phase.Spent, now);
                return;
            }
        }
    }

    /// <param name="isDown">Null leaves it as it is.</param>
    private static PadState Give(in PadState state, PadControl control, bool? isDown)
    {
        if (isDown is not { } down) return state;
        switch (control)
        {
            case PadControl.LeftTrigger: return state with { LeftTrigger = down ? 1 : 0 };
            case PadControl.RightTrigger: return state with { RightTrigger = down ? 1 : 0 };
        }

        if (PadControls.IsExtra(control)) return state with { Extras = down ? state.Extras | PadControls.BitOf(control) : state.Extras & ~PadControls.BitOf(control) };
        var button = PadControls.ButtonOf(control);
        return state with { Buttons = down ? state.Buttons | button : state.Buttons & ~button };
    }
}
