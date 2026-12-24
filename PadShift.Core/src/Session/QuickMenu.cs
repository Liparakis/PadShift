using System.Numerics;
using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Core.Settings;

namespace PadShift.Core.Session;

/// <param name="Chosen">The place that is chosen, clockwise from the top, or null.</param>
/// <param name="StaysOpen">True when it was opened without holding a button, so choosing needs a press.</param>
public sealed record QuickMenuView(QuickMenuLayout Layout, int? Chosen, bool StaysOpen);

/// <param name="Run">The action to run now, by its ID.</param>
/// <param name="HasMoved">Another place was chosen.</param>
/// <param name="IsTap">The button was only tapped, so it does its usual job.</param>
/// <param name="IsOver">The menu closed in this update. What is still held must not reach anything else.</param>
public readonly record struct QuickMenuStep(string? Run, bool HasMoved, bool IsTap, bool IsOver);

/// <summary>
/// The quick menu. Hold Menu, point with the left stick or the D-pad, and let go. It can also stay open, for people
/// who cannot hold a button and move a stick at once. Then A or RT runs the choice, and B or Menu closes it.
/// </summary>
/// <remarks>
/// Pointing counts from the first moment, before the menu is drawn, so a practiced flick never waits for it. A stick that
/// was already in use keeps moving the pointer until it returns to the middle.
/// </remarks>
public sealed class QuickMenu
{
    private const float ChooseTilt = 0.6f;
    private const float RestTilt = 0.35f;
    private const double PlaceDegrees = 360.0 / QuickMenuLayout.Places;
    // Past the border between two places by this much before the choice changes, so it cannot flicker there.
    private const double BorderDegrees = 6;
    // After a flick the stick is often back in the middle a moment before the button is let go.
    private const double FlickSeconds = 0.25;
    private const double RepeatDelay = 0.4;
    private const double RepeatInterval = 0.09;

    private enum Mode { Closed, Held, StaysOpen }

    private Mode _mode;
    private double _since;
    private bool _isStickFree;
    private float _lastTilt;
    private bool _wasUsed;
    private int? _chosen;
    private double _centeredAt;
    private bool _isByStick;
    private double _nextRepeat;
    private bool _hasRepeated;
    private QuickMenuView? _view;

    public bool IsOpen => _mode != Mode.Closed;

    /// <summary>True while the left stick belongs to the menu. After it closes, until the stick was let go.</summary>
    public bool OwnsStick { get; private set; }

    /// <summary>What to draw, or null before the button was held long enough.</summary>
    public QuickMenuView? View { get; private set; }

    /// <summary>Opens it to stay.</summary>
    public void Open(double now)
    {
        if (_mode == Mode.Closed) Begin(Mode.StaysOpen, now, true);
    }

    public void Close()
    {
        _mode = Mode.Closed;
        _chosen = null;
        View = null;
    }

    /// <summary>Closes it and forgets the stick.</summary>
    public void Reset()
    {
        Close();
        OwnsStick = false;
    }

    /// <param name="stick">The left stick, after its deadzone.</param>
    /// <param name="isPulled">RT was pulled in this update.</param>
    /// <param name="holdSeconds">How long the button is held before the menu shows. A shorter press is a tap.</param>
    public QuickMenuStep Update(LayerArbiter input, Vector2 stick, bool isPulled, bool mayOpen, QuickMenuLayout layout, double now, double holdSeconds)
    {
        const InputLayer layer = InputLayer.Base;
        var tilt = stick.Length();
        var wasAtRest = _lastTilt < RestTilt;
        _lastTilt = tilt;
        if (_mode == Mode.Closed)
        {
            if (OwnsStick && tilt < RestTilt) OwnsStick = false;
            if (!mayOpen || !input.Pressed(layer, PadButtons.Menu)) return default;
            Begin(Mode.Held, now, wasAtRest);
        }
        else if (input.Modifier != layer || input.Pressed(layer, PadButtons.B) || (_mode == Mode.StaysOpen && input.Pressed(layer, PadButtons.Menu)))
        {
            Close();
            return new QuickMenuStep { IsOver = true };
        }

        var before = _chosen;
        Point(input.Pressed(layer, PadButtons.DPad) ? input.HeldButtons(layer) & PadButtons.DPad : PadButtons.None, stick, tilt, layout, now);
        if (_chosen != before) (_nextRepeat, _hasRepeated) = (now + RepeatDelay, false);

        var step = _mode == Mode.Held ? Hold(input, layout, now, holdSeconds) : Stay(input, isPulled, layout);
        if (step.IsOver) Close();
        else ShowView(layout, now, holdSeconds);
        return step with { HasMoved = _chosen is not null && _chosen != before };
    }

    private void Begin(Mode mode, double now, bool isStickFree)
    {
        (_mode, _since, _chosen, _wasUsed, _view) = (mode, now, null, false, null);
        OwnsStick = _isStickFree = isStickFree;
    }

    private void Point(PadButtons directions, Vector2 stick, float tilt, QuickMenuLayout layout, double now)
    {
        if (directions != PadButtons.None)
        {
            var way = new Vector2(
                (directions.HasFlag(PadButtons.Right) ? 1 : 0) - (directions.HasFlag(PadButtons.Left) ? 1 : 0),
                (directions.HasFlag(PadButtons.Down) ? 1 : 0) - (directions.HasFlag(PadButtons.Up) ? 1 : 0));
            if (way != Vector2.Zero) Choose(PlaceOf(way, null), false, layout);
            return;
        }

        if (!_isStickFree)
        {
            if (tilt < RestTilt) OwnsStick = _isStickFree = true;
            return;
        }

        if (tilt >= RestTilt) _centeredAt = now;
        if (tilt >= ChooseTilt) Choose(PlaceOf(stick, _isByStick ? _chosen : null), true, layout);
        else if (_mode == Mode.Held && _isByStick && now - _centeredAt > FlickSeconds) _chosen = null;
    }

    private void Choose(int place, bool isByStick, QuickMenuLayout layout) =>
        (_chosen, _isByStick, _wasUsed) = (layout.Actions[place] is null ? null : place, isByStick, true);

    private static int PlaceOf(Vector2 way, int? current)
    {
        var degrees = Math.Atan2(way.X, -way.Y) * 180 / Math.PI;
        if (current is { } place && Math.Abs(Math.IEEERemainder(degrees - place * PlaceDegrees, 360)) < PlaceDegrees / 2 + BorderDegrees) return place;
        return ((int)Math.Round(degrees / PlaceDegrees) + QuickMenuLayout.Places) % QuickMenuLayout.Places;
    }

    private QuickMenuStep Hold(LayerArbiter input, QuickMenuLayout layout, double now, double holdSeconds)
    {
        var action = _chosen is { } place ? layout.Actions[place] : null;
        if (!input.Held(InputLayer.Base, PadButtons.Menu))
        {
            return new QuickMenuStep { IsOver = true, Run = _hasRepeated ? null : action, IsTap = !_wasUsed && now - _since < holdSeconds };
        }

        if (action is null || now < _nextRepeat || BuiltInActions.Find(action)?.Repeats != true) return default;
        _nextRepeat = now + RepeatInterval;
        _hasRepeated = true;
        return new QuickMenuStep { Run = action };
    }

    private QuickMenuStep Stay(LayerArbiter input, bool isPulled, QuickMenuLayout layout)
    {
        if (_chosen is not { } place || !(isPulled || input.Pressed(InputLayer.Base, PadButtons.A))) return default;
        var action = layout.Actions[place];
        return new QuickMenuStep { Run = action, IsOver = BuiltInActions.Find(action)?.Repeats != true };
    }

    private void ShowView(QuickMenuLayout layout, double now, double holdSeconds)
    {
        if (_mode == Mode.Held && now - _since < holdSeconds) return;
        if (_view is null || _view.Chosen != _chosen || !_view.Layout.Equals(layout)) _view = new QuickMenuView(layout, _chosen, _mode == Mode.StaysOpen);
        View = _view;
    }
}
