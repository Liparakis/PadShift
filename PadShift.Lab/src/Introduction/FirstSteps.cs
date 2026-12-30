using PadShift.Core.Input;
using PadShift.Core.Session;

namespace PadShift.Lab.Introduction;

/// <summary>
///     Shows a new user one thing at a time and goes on as soon as they do it. Nothing has to be read to the end, nothing
///     is locked, and whoever ignores it is left alone.
/// </summary>
internal sealed class FirstSteps {
    // Long enough to see that it worked.
    private const double Shown = 0.7, Least = 1, Patience = 15, LastShown = 6;
    private const int MostIgnored = 2;

    private static readonly Step[] Steps = [
        new("steps.move", [PadControl.LeftStick], (pad, _) => pad.LeftStick.Length() > 0.5),
        new("steps.click", [PadControl.RightTrigger], (pad, _) =>
            pad.RightTrigger > 0.5 || (pad.Buttons & PadButtons.A) != 0),
        new("steps.scroll", [PadControl.RightStick], (pad, _) => pad.RightStick.Length() > 0.5),
        new("steps.jump", [PadControl.DPad], (pad, _) =>
            (pad.Buttons & (PadButtons.Up | PadButtons.Down | PadButtons.Left | PadButtons.Right)) != 0),
        new("steps.type", [PadControl.Y, PadControl.B], (_, view) => view.Keyboard is not null),
        new("steps.menu", [PadControl.Menu], (_, view) => view.Menu is not null),
        // Nobody should have to stop PadShift to get through this.
        new("steps.pause", [PadControl.View, PadControl.Menu], null)
    ];

    private int _at, _ignored;
    private double? _doneAt;
    private double _from = double.NaN;

    public bool IsOver => _at >= Steps.Length || _ignored >= MostIgnored;

    /// <summary>The text of the step to show and the buttons it names, or null.</summary>
    public (string Text, PadControl[] Controls)? Now => IsOver || double.IsNaN(_from)
        ? null
        : (Steps[_at].Text, Steps[_at].Controls);

    /// <param name="now">In seconds, on a clock that only moves forward.</param>
    public void Update(in PadState reading, LabView view, double now) {
        // It waits while there is no controller, and during a game or a pause.
        if (IsOver || view.State != SessionState.Running) return;
        if (double.IsNaN(_from)) _from = now;
        var step = Steps[_at];
        if (step.IsDone?.Invoke(reading, view) == true) _doneAt ??= Math.Max(now, _from + Least);
        if (_doneAt is { } done && now >= done + Shown) Next(false, now);
        else if (_doneAt is null && now - _from >= (step.IsDone is null ? LastShown : Patience))
            Next(step.IsDone is not null, now);
    }

    private void Next(bool isIgnored, double now) {
        _ignored = isIgnored ? _ignored + 1 : 0;
        (_at, _from, _doneAt) = (_at + 1, now, null);
    }

    /// <param name="IsDone">Whether the user is doing it. Null for one that is only shown.</param>
    private sealed record Step(string Text, PadControl[] Controls, Func<PadState, LabView, bool>? IsDone);
}
