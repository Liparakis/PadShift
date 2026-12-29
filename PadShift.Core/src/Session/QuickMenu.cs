using System.Numerics;
using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Core.Settings;

namespace PadShift.Core.Session;

/// <param name="Chosen">The place that is chosen, clockwise from the top, or null.</param>
/// <param name="StaysOpen">True when no button is held for it, so choosing needs a press.</param>
/// <param name="WillClose">True when letting go now closes it, since something was chosen and left again.</param>
/// <param name="Windows">The open windows on the wheel, by the ID that stands for them there, or null.</param>
public sealed record QuickMenuView(
    QuickMenuLayout Layout,
    int? Chosen,
    bool StaysOpen,
    bool WillClose = false,
    IReadOnlyDictionary<string, OpenWindow>? Windows = null
) {
    /// <summary>True for the wheel of View instead of the user's own.</summary>
    public bool IsMovement => ReferenceEquals(Layout, LabCommands.Movement);
}

/// <param name="Run">The action to run now, by its ID.</param>
/// <param name="HasMoved">Another place was chosen.</param>
/// <param name="Tapped">The role of a button that was only tapped, so it does its usual job.</param>
/// <param name="IsOver">The menu closed in this update. What is still held must not reach anything else.</param>
public readonly record struct QuickMenuStep(string? Run, bool HasMoved, PadControl? Tapped, bool IsOver);

/// <summary>
///     The two wheels: hold Menu for the quick menu, or View for the movement of the pointer. Let go while pointing to
///     run
///     it. Let
///     go without pointing and the wheel stays open, so nobody has to hold a button and point with the same thumb.
///     Then A
///     or RT
///     runs the choice, and B, View, or Menu closes it. Either stick points, and so does the D-pad.
/// </summary>
/// <remarks>
///     Pointing counts from the first moment, before the menu is drawn, so a practiced flick never waits for it. A
///     stick
///     that
///     was already in use keeps moving the pointer until it returns to the middle.
/// </remarks>
public sealed class QuickMenu {
    private const float ChooseTilt = 0.6f;

    private const float RestTilt = 0.35f;

    // After a flick the stick is often back in the middle a moment before the button is let go.
    private const double FlickSeconds = 0.25;
    private const double RepeatDelay = 0.4;
    private const double RepeatInterval = 0.09;
    private double _centeredAt;
    private int? _chosen;
    private bool _hasRepeated;
    private bool _isByStick;
    private bool _isStickFree;
    private float _lastTilt;
    private QuickMenuLayout _layout = QuickMenuLayout.Default;

    private Mode _mode;
    private IReadOnlyDictionary<string, OpenWindow>? _windows;
    private double _nextRepeat;
    private PadButtons _opener;
    private double _since;
    private QuickMenuView? _view;
    private bool _wasUsed;

    public bool IsOpen => _mode != Mode.Closed;

    /// <summary>True while the sticks belong to the menu. After it closes, until they were let go.</summary>
    public bool OwnsSticks { get; private set; }

    /// <summary>What to draw, or null before the button was held long enough.</summary>
    public QuickMenuView? View { get; private set; }

    /// <summary>Opens it to stay.</summary>
    /// <param name="windows">See <see cref="QuickMenuView.Windows" />. The first place is then chosen already.</param>
    public void Open(QuickMenuLayout layout, double now, IReadOnlyDictionary<string, OpenWindow>? windows = null) {
        if (_mode != Mode.Closed) return;
        Begin(Mode.StaysOpen, PadButtons.None, layout, now, _lastTilt < RestTilt);

        // A stick that is still tilted, as after the flick that opened it, moves nothing and chooses nothing until it
        // was let go.
        OwnsSticks = true;
        _windows = windows;
        if (windows is not null) _chosen = 0;
    }

    public void Close() {
        _mode = Mode.Closed;
        _chosen = null;
        View = null;
    }

    /// <summary>Closes it and forgets the stick.</summary>
    public void Reset() {
        Close();
        OwnsSticks = false;
    }

    /// <param name="left">The left stick, after its deadzone.</param>
    /// <param name="isPulled">RT was pulled in this update.</param>
    /// <param name="quick">What Menu opens, or null while Menu has another job.</param>
    /// <param name="holdSeconds">How long the button is held before the menu shows. A shorter press is a tap.</param>
    public QuickMenuStep Update(
        LayerArbiter input,
        Vector2 left,
        Vector2 right,
        bool isPulled,
        bool mayOpen,
        QuickMenuLayout? quick,
        double now,
        double holdSeconds
    ) {
        const InputLayer layer = InputLayer.Base;
        const PadButtons openers = PadButtons.View | PadButtons.Menu;
        var stick = left.LengthSquared() >= right.LengthSquared() ? left : right;
        var tilt = stick.Length();
        var wasAtRest = _lastTilt < RestTilt;
        _lastTilt = tilt;
        if (_mode == Mode.Closed) {
            if (OwnsSticks && tilt < RestTilt) OwnsSticks = false;

            // Both together stop PadShift, so they open nothing.
            var held = input.HeldButtons(layer) & openers;
            if (!mayOpen || !input.Pressed(layer, openers) || held == openers) return default;
            if (held == PadButtons.View) Begin(Mode.Held, held, LabCommands.Movement, now, wasAtRest);
            else if (quick is not null) Begin(Mode.Held, held, quick, now, wasAtRest);
            else return default;
        } else if (input.Modifier != layer || input.Pressed(layer, PadButtons.B) || input.Pressed(
                       layer, _mode == Mode.Held ? openers & ~_opener : openers
                   )) {
            Close();
            return new QuickMenuStep { IsOver = true };
        }

        var before = _chosen;
        Point(
            input.Pressed(layer, PadButtons.DPad) ? input.HeldButtons(layer) & PadButtons.DPad : PadButtons.None, stick,
            tilt, now
        );
        if (_chosen != before) (_nextRepeat, _hasRepeated) = (now + RepeatDelay, false);

        var step = _mode == Mode.Held ? Hold(input, now, holdSeconds) : Stay(input, isPulled);
        if (step.IsOver) Close();
        else ShowView(now, holdSeconds);
        return step with { HasMoved = _chosen is not null && _chosen != before };
    }

    private void Begin(Mode mode, PadButtons opener, QuickMenuLayout layout, double now, bool isStickFree) {
        (_opener, _layout, _windows) = (opener, layout, null);
        (_mode, _since, _chosen, _wasUsed, _view) = (mode, now, null, false, null);
        OwnsSticks = _isStickFree = isStickFree;
    }

    private void Point(PadButtons directions, Vector2 stick, float tilt, double now) {
        if (directions != PadButtons.None) {
            var way = new Vector2(
                (directions.HasFlag(PadButtons.Right) ? 1 : 0) - (directions.HasFlag(PadButtons.Left) ? 1 : 0),
                (directions.HasFlag(PadButtons.Down) ? 1 : 0) - (directions.HasFlag(PadButtons.Up) ? 1 : 0)
            );
            if (way != Vector2.Zero) Choose(EightWays.Of(way, null), false);
            return;
        }

        if (!_isStickFree) {
            if (tilt < RestTilt) OwnsSticks = _isStickFree = true;
            return;
        }

        if (tilt >= RestTilt) _centeredAt = now;
        if (tilt >= ChooseTilt) Choose(EightWays.Of(stick, _isByStick ? _chosen : null), true);
        else if (_mode == Mode.Held && _isByStick && now - _centeredAt > FlickSeconds) _chosen = null;
    }

    private void Choose(int place, bool isByStick) {
        (_chosen, _isByStick, _wasUsed) = (_layout.Actions[place] is null ? null : place, isByStick, true);
    }

    private QuickMenuStep Hold(LayerArbiter input, double now, double holdSeconds) {
        var action = _chosen is { } place ? _layout.Actions[place] : null;
        if (!input.Held(InputLayer.Base, _opener)) {
            if (_wasUsed) return new QuickMenuStep { IsOver = true, Run = _hasRepeated ? null : action };
            if (now - _since < holdSeconds) {
                return new QuickMenuStep
                    { IsOver = true, Tapped = _opener == PadButtons.View ? PadControl.View : PadControl.Menu };
            }

            _mode = Mode.StaysOpen;
            return default;
        }

        if (action is null || now < _nextRepeat || BuiltInActions.Find(action)?.Repeats != true) return default;
        _nextRepeat = now + RepeatInterval;
        _hasRepeated = true;
        return new QuickMenuStep { Run = action };
    }

    private QuickMenuStep Stay(LayerArbiter input, bool isPulled) {
        if (!isPulled && !input.Pressed(InputLayer.Base, PadButtons.A)) return default;
        var action = _chosen is { } place ? _layout.Actions[place] : null;

        // What can be wanted several times, or turned back at once, leaves it open.
        var stays = action is not null && (BuiltInActions.Find(action)?.Repeats == true ||
                                           LabCommands.AbilityOf(action) != Abilities.None);
        return new QuickMenuStep { Run = action, IsOver = !stays };
    }

    private void ShowView(double now, double holdSeconds) {
        if (_mode == Mode.Held && now - _since < holdSeconds) return;
        var (staysOpen, willClose) = (_mode == Mode.StaysOpen, _mode == Mode.Held && _wasUsed && _chosen is null);
        if (_view is null || _view.Chosen != _chosen || _view.StaysOpen != staysOpen || _view.WillClose != willClose)
            _view = new QuickMenuView(_layout, _chosen, staysOpen, willClose, _windows);
        View = _view;
    }

    private enum Mode {
        Closed,
        Held,
        StaysOpen
    }
}
