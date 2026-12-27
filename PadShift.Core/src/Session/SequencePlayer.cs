using PadShift.Core.Actions;

namespace PadShift.Core.Session;

/// <summary>Hands out the steps of one <see cref="ActionSequence" /> when each is due. Input thread only.</summary>
/// <remarks>
///     It ends when PadShift pauses, the controller goes, or PadShift's own window takes over. It goes on when the
///     profile changes, since switching apps can do that.
/// </remarks>
internal sealed class SequencePlayer(Action<string> run) {
    private double _due;
    private string? _id;
    private bool _isStepping;
    private int _next;
    private ActionSequence? _playing;

    /// <summary>Starts one instead of what is playing. The one that is playing already stops, so its button also ends it.</summary>
    /// <returns>False when a step asked for it, which could go on forever.</returns>
    public bool Start(string id, ActionSequence sequence, double now) {
        if (_isStepping) return false;
        var isSame = _playing is not null && _id == id;
        Cancel();
        if (isSame) return true;
        (_playing, _id, _next, _due) = (sequence, id, 0, now + sequence.Steps[0].WaitMs / 1000.0);
        return true;
    }

    public void Cancel() {
        _playing = null;
    }

    public void Update(double now) {
        if (_playing is not { } sequence || now < _due) return;
        var step = sequence.Steps[_next++];
        if (_next == sequence.Steps.Length) _playing = null;
        else _due = now + ActionSequence.Gap + sequence.Steps[_next].WaitMs / 1000.0;
        _isStepping = true;
        try {
            run(step.Action);
        } finally {
            _isStepping = false;
        }
    }
}
