namespace PadShift.Lab.Studio;

/// <summary>What a design was before each change, while it is open in the editor.</summary>
internal sealed class DesignHistory {
    private const int Most = 100;
    private readonly List<Design> _before = [];
    private readonly Stack<Design> _undone = [];

    public bool CanUndo => _before.Count > 0;
    public bool CanRedo => _undone.Count > 0;

    public void Remember(Design before) {
        _before.Add(before);
        _undone.Clear();
        if (_before.Count > Most) _before.RemoveAt(0);
    }

    /// <returns>What to go back to, or null when there is nothing.</returns>
    public Design? Undo(Design now) {
        if (!CanUndo) return null;
        var before = _before[^1];
        _before.RemoveAt(_before.Count - 1);
        _undone.Push(now);
        return before;
    }

    /// <returns>What was undone last, or null when there is nothing.</returns>
    public Design? Redo(Design now) {
        if (!_undone.TryPop(out var next)) return null;
        _before.Add(now);
        return next;
    }
}
