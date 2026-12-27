namespace PadShift.Core.Input;

/// <summary>Finds combos, before any other reading of the buttons. See <see cref="PadCombo" />.</summary>
/// <remarks>
///     From the second button of a combo on, its buttons are taken: nothing else sees them until they are let go. A combo
///     runs
///     on its last button. One that a longer combo starts with runs after a pause, on another button, or when the first
///     button is
///     let go. The first button stays ready for the next combo while it is held. Input thread only.
/// </remarks>
/// <param name="gestures">Keeps most first buttons back until it is clear that no combo follows.</param>
internal sealed class ComboReader(GestureReader gestures) {
    private static readonly PadControl[] Pressable = [.. PadControls.All.Where(ControlMap.CanRun)];

    private readonly bool[] _isDown = new bool[PadControls.All.Count];

    private readonly bool[] _isTaken = new bool[PadControls.All.Count];

    // Both bounded by the number of controls.
    private readonly List<PadControl> _pressed = [];
    private readonly List<PadControl> _starters = [];
    private PadControl? _held;
    private ControlMap? _map;
    private ComboNode? _node;
    private double _since;

    /// <summary>Whether a button was taken that something else already uses. It must let go without doing what a release does.</summary>
    public bool TookOver { get; private set; }

    private ComboNode? Root => _held is { } held ? _map!.ComboStarts.GetValueOrDefault(held) : null;

    /// <param name="may">Whether combos count now.</param>
    /// <param name="started">Gets the actions to run.</param>
    public PadState Apply(
        in PadState reading,
        ControlMap map,
        double pause,
        double now,
        bool may,
        List<string> started
    ) {
        TookOver = false;
        var isNew = !ReferenceEquals(map, _map) && !map.Equals(_map);
        _map = map;
        if (isNew) Forget();
        if (map.ComboStarts.Count == 0) return reading;

        _pressed.Clear();
        foreach (var control in Pressable) {
            var wasDown = _isDown[(int) control];
            var isDown = GestureReader.IsDown(reading, control, wasDown);
            _isDown[(int) control] = isDown;
            if (isDown && !wasDown && !isNew) _pressed.Add(control);
            if (!isDown && wasDown) LetGo(control);
        }

        if (!may) {
            _starters.Clear();
            _node = null;
        } else {
            foreach (var control in _pressed) {
                if (_held is null && map.ComboStarts.ContainsKey(control)) _starters.Add(control);
            }

            foreach (var control in _pressed) Press(control);
            if (_node is { Action: not null } && _node != Root && now - _since >= pause) Finish();
        }

        return Hide(reading);

        void LetGo(PadControl control) {
            _isTaken[(int) control] = false;
            _starters.Remove(control);
            if (control != _held) return;
            if (may) Finish();
            (_held, _node) = (null, null);
        }

        void Press(PadControl control) {
            if (_held is null && FindStarter(control) is { } starter) {
                TookOver |= IsLate(starter);
                gestures.Spend(starter, now);
                _isTaken[(int) starter] = true;
                (_held, _node) = (starter, map.ComboStarts[starter]);
                _starters.Clear();
            }

            if (_held is null || control == _held || _node is null) return;
            _isTaken[(int) control] = true;
            if (!_node.Next.ContainsKey(control)) Finish();
            if (!_node.Next.TryGetValue(control, out var next)) return;
            (_node, _since) = (next, now);
            if (next.Next.Count == 0) Finish();
        }

        // Runs what was pressed so far, if that is a combo, and starts over.
        void Finish() {
            if (_node is { Action: { } action }) started.Add(action);
            if (_node is not null) _node = Root;
        }
    }

    private void Forget() {
        Array.Clear(_isTaken);
        _starters.Clear();
        (_held, _node) = (null, null);
    }

    // The button that was pressed last counts, when several are held.
    private PadControl? FindStarter(PadControl next) {
        for (var i = _starters.Count - 1; i >= 0; i--) {
            var starter = _starters[i];
            if (starter != next && _map!.ComboStarts[starter].Next.ContainsKey(next) &&
                gestures.CanStartCombo(starter, IsLate(starter))) return starter;
        }

        return null;
    }

    // These do nothing yet when they are pressed, so they are not kept back.
    private bool IsLate(PadControl control) {
        return _map!.IsLate(control);
    }

    private PadState Hide(in PadState reading) {
        var state = reading;
        foreach (var control in Pressable) {
            // The start of a pull must not click or slow the pointer when it is about to be part of a combo.
            var isStarting = control is PadControl.LeftTrigger or PadControl.RightTrigger && !_isDown[(int) control] &&
                             (_held is not null || FindStarter(control) is not null);
            if (_isTaken[(int) control] || isStarting) state = GestureReader.Give(state, control, false);
        }

        return state;
    }
}
