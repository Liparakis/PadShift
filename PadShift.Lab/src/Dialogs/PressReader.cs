using PadShift.Core.Input;

namespace PadShift.Lab.Dialogs;

/// <summary>
///     Tells which real buttons went down or up between two readings. What is held at the start counts for nothing
///     until it was let go.
/// </summary>
internal sealed class PressReader {
    private const float Pull = 0.5f;
    private static readonly PadControl[] Buttons = [.. PadControls.All.Where(ControlMap.CanRun)];

    private readonly HashSet<PadControl> _down = [];
    private bool _isReady;

    public List<PadControl> Pressed { get; } = [];
    public List<PadControl> Released { get; } = [];

    /// <summary>Whether a button is down. A trigger counts from half way.</summary>
    public bool IsDown(PadControl button) {
        return _isReady && _down.Contains(button);
    }

    public void Read(in PadState reading) {
        Pressed.Clear();
        Released.Clear();
        foreach (var button in Buttons) {
            var isDown = button switch {
                PadControl.LeftTrigger => reading.LeftTrigger >= Pull,
                PadControl.RightTrigger => reading.RightTrigger >= Pull, _ => reading.IsDown(button)
            };
            if (isDown && _down.Add(button)) Pressed.Add(button);
            else if (!isDown && _down.Remove(button)) Released.Add(button);
        }

        if (_isReady) return;
        _isReady = _down.Count == 0;
        Pressed.Clear();
        Released.Clear();
    }
}
