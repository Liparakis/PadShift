using System.Numerics;

namespace PadShift.Core.Input;

/// <summary>
///     Rewrites a reading so each input arrives as the role it plays. Runs before everything else except
///     the stop gesture, which always uses the real buttons.
/// </summary>
public sealed class ControlRemapper {
    private const float DirectionPress = 0.55f;
    private const float DirectionRelease = 0.4f;
    private const float PullPress = 0.5f;
    private const float PullRelease = 0.3f;

    private static readonly PadControl[] Buttons = [
        PadControl.A, PadControl.B, PadControl.X, PadControl.Y, PadControl.LeftBumper, PadControl.RightBumper,
        PadControl.View, PadControl.Menu
    ];

    // In the order of Direction.
    private static readonly Vector2[] Ways = [new(0, -1), new(0, 1), new(-1, 0), new(1, 0)];

    // Held controls that have an action, and whether that press runs it. Decided once, so letting go of a
    // modifier never turns a held button into another one.
    private readonly Dictionary<PadControl, bool> _acting = [];
    private readonly ComboReader _combos;
    private readonly GestureReader _gestures = new();
    private readonly List<string> _started = [];

    // The direction a stick holds while it plays the D-pad. The gap between the two limits keeps a
    // stick near one of them from repeating presses.
    private PadButtons _direction;

    public ControlRemapper() {
        _combos = new ComboReader(_gestures);
    }

    /// <summary>Whether a combo took a button that is already in use. What uses it must let go of it.</summary>
    public bool TookOver => _combos.TookOver;

    /// <summary>The custom actions that the last reading started.</summary>
    public IReadOnlyList<string> Started => _started;

    /// <param name="now">In seconds, for gestures.</param>
    /// <param name="mayRun">Whether custom actions run at all now.</param>
    /// <param name="mayCombine">Whether combos count now.</param>
    /// <param name="always">An action that takes the place of a button's role even without <paramref name="mayReplace"/>.</param>
    /// <param name="mayReplace">Whether they may take the place of a button's usual role now. Extra buttons have none.</param>
    public PadState Apply(
        in PadState reading,
        ControlMap map,
        bool mayRun = false,
        bool mayReplace = false,
        GestureTimes times = default,
        double now = 0,
        bool mayCombine = false,
        string? always = null
    ) {
        _started.Clear();
        var state = _gestures.Apply(
            _combos.Apply(reading, map, times.ComboPause, now, mayCombine, _started), map, times, now, mayRun,
            mayReplace, _started, always
        );
        for (var i = 0; i < map.Actions.Count; i++)
            state = TakeAction(
                state, map, map.Actions[i], mayRun, mayRun && (mayReplace || map.Actions[i].Action == always)
            );
        if (ReferenceEquals(map, ControlMap.Default) && state.Extras == 0) return state;
        var buttons = PadButtons.None;
        foreach (var control in Buttons) {
            if ((state.Buttons & PadControls.ButtonOf(control)) != 0)
                buttons |= PadControls.ButtonOf(map.RoleOf(control));
        }

        var (left, right) = (Vector2.Zero, Vector2.Zero);
        Give(
            map.RoleOf(PadControl.LeftStick), Turn(state.LeftStick, PadControl.LeftStick, map),
            state.Buttons & PadButtons.LeftStick
        );
        Give(
            map.RoleOf(PadControl.RightStick), Turn(state.RightStick, PadControl.RightStick, map),
            state.Buttons & PadButtons.RightStick
        );
        var directions = PadButtons.None;
        for (var direction = PadControl.DPadUp; direction <= PadControl.DPadRight; direction++) {
            if ((state.Buttons & PadControls.ButtonOf(direction)) != 0)
                directions |= PadControls.ButtonOf(map.RoleOf(direction));
        }

        if (map.RoleOf(PadControl.DPad) == PadControl.DPad) buttons |= directions;
        else Give(map.RoleOf(PadControl.DPad), Tilt(directions), PadButtons.None);
        var swapped = map.RoleOf(PadControl.LeftTrigger) != PadControl.LeftTrigger;
        var (leftTrigger, rightTrigger) =
            swapped ? (state.RightTrigger, state.LeftTrigger) : (state.LeftTrigger, state.RightTrigger);
        for (var held = state.Extras; held != 0; held &= held - 1) {
            var extra = PadControl.LeftPaddle1 + (int) UInt128.TrailingZeroCount(held);
            var role = map.JobOf(extra);
            if (role == PadControl.LeftTrigger) leftTrigger = 1;
            else if (role == PadControl.RightTrigger) rightTrigger = 1;
            else if (role != extra) buttons |= PadControls.ButtonOf(role);
        }

        return new PadState(buttons, left, right, leftTrigger, rightTrigger);

        void Give(PadControl role, Vector2 tilt, PadButtons click) {
            switch (role) {
                case PadControl.LeftStick:
                    left = tilt;
                    if (click != 0) buttons |= PadButtons.LeftStick;
                    break;
                case PadControl.RightStick:
                    right = tilt;
                    if (click != 0) buttons |= PadButtons.RightStick;
                    break;
                default:
                    _direction = Direct(tilt);
                    buttons |= _direction | click;
                    break;
            }
        }
    }

    // Removes a control that runs its action from the reading, so nothing else sees it.
    private PadState TakeAction(
        in PadState state,
        ControlMap map,
        (PadControl Control, string Action) binding,
        bool mayRun,
        bool mayReplace
    ) {
        var (control, action) = binding;
        var isExtra = PadControls.IsExtra(control);

        // These do something else while held. Only their tap is replaced, by ButtonActions.
        if (map.RoleOf(control) is PadControl.B or PadControl.LeftBumper or PadControl.View or PadControl.Menu &&
            !isExtra) return state;
        var pull = control switch {
            PadControl.LeftTrigger => state.LeftTrigger, PadControl.RightTrigger => state.RightTrigger, _ => 0
        };
        var isKnown = _acting.TryGetValue(control, out var runs);
        if (!state.IsDown(control) && pull < (isKnown ? PullRelease : PullPress)) {
            _acting.Remove(control);
            runs = pull > 0 && mayReplace; // The start of a pull must not do half of the usual role.
        } else if (!isKnown) {
            _acting[control] = runs = isExtra ? mayRun : mayReplace;
            if (runs) _started.Add(action);
        }

        if (!runs) return state;
        return control switch {
            PadControl.LeftTrigger => state with { LeftTrigger = 0 },
            PadControl.RightTrigger => state with { RightTrigger = 0 },
            _ when isExtra => state with { Extras = state.Extras & ~PadControls.BitOf(control) },
            _ => state with { Buttons = state.Buttons & ~PadControls.ButtonOf(control) }
        };
    }

    // Moves the part of a tilt that goes in each direction to the direction it plays.
    private static Vector2 Turn(Vector2 tilt, PadControl stick, ControlMap map) {
        var turned = Vector2.Zero;
        var first = PadControls.FirstDirectionOf(stick);
        for (var i = 0; i < Ways.Length; i++) {
            turned += Math.Max(0, Vector2.Dot(tilt, Ways[i])) * Ways[map.RoleOf(first + i) - first];
        }

        return turned;
    }

    private PadButtons Direct(Vector2 tilt) {
        var strength = Math.Max(Math.Abs(tilt.X), Math.Abs(tilt.Y));
        if (strength < (_direction == PadButtons.None ? DirectionPress : DirectionRelease)) return PadButtons.None;
        return Math.Abs(tilt.X) > Math.Abs(tilt.Y)
            ? tilt.X > 0 ? PadButtons.Right : PadButtons.Left
            : tilt.Y > 0
                ? PadButtons.Down
                : PadButtons.Up;
    }

    private static Vector2 Tilt(PadButtons buttons) {
        var tilt = new Vector2(
            ((buttons & PadButtons.Right) != 0 ? 1 : 0) - ((buttons & PadButtons.Left) != 0 ? 1 : 0),
            ((buttons & PadButtons.Down) != 0 ? 1 : 0) - ((buttons & PadButtons.Up) != 0 ? 1 : 0)
        );
        return tilt == Vector2.Zero ? tilt : Vector2.Normalize(tilt);
    }
}
