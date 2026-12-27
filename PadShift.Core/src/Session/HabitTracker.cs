using System.Numerics;
using PadShift.Core.Calibration;
using PadShift.Core.Habits;
using PadShift.Core.Scene;

namespace PadShift.Core.Session;

/// <summary>Watches how the user moves and clicks, and tells the <see cref="HabitMemory" />. Input thread only.</summary>
internal sealed class HabitTracker(HabitMemory memory) {
    private const int MostExits = 32;

    private readonly Dictionary<string, int> _exits = [];
    private string? _key;
    private string? _lastClicked;
    private Vector2? _start;
    private double _steering;
    private double _strength = 1;
    private string? _targetId;
    private bool _wasClicked;

    /// <summary>Follows the item near the pointer, and returns how much it should hold the pointer.</summary>
    /// <param name="isSteering">Whether the stick is moving the pointer. Only then leaving an item means passing it.</param>
    public double Follow(SceneSnapshot scene, Target? item, Vector2 pointer, bool isSteering, double seconds) {
        if (!memory.IsOn) {
            Reset();
            return 1;
        }

        if (isSteering) {
            _start ??= pointer;
            _steering += seconds;
        }

        // The name is hashed only when the item changes, not on every reading.
        if (item?.Id == _targetId) return _strength;
        if (_targetId is { } old && isSteering && _exits.Count < MostExits)
            _exits[old] = _exits.GetValueOrDefault(old) + 1;
        if (_key is { } left && isSteering && !_wasClicked) memory.Passed(left);
        (_targetId, _wasClicked) = (item?.Id, false);
        _key = item is not null && scene.Find(item.WindowId) is { } window ? memory.KeyOf(window.AppKey, item) : null;
        return _strength = _key is null ? 1 : memory.StrengthOf(_key, item!.Kind, _lastClicked);
    }

    /// <param name="wasJumpedTo">True when the D-pad chose it. That says nothing about how the hand moves the stick.</param>
    public void Clicked(SceneSnapshot scene, Target? item, bool wasJumpedTo) {
        if (!memory.IsOn) return;
        if (item is not null && !wasJumpedTo && _start is { } start) {
            var size = Math.Min(item.Visible.Width, item.Visible.Height);
            memory.Learn(
                new AimTry(
                    Vector2.Distance(start, item.Visible.Center), size, _steering, _exits.GetValueOrDefault(item.Id)
                )
            );
        }

        StartOver();
        var key = item is not null && scene.Find(item.WindowId) is { } window
            ? memory.KeyOf(window.AppKey, item)
            : null;
        if (key is not null) memory.Clicked(key, _lastClicked);
        if (key is not null && key == _key) _wasClicked = true;
        _lastClicked = key;
    }

    public void Reset() {
        (_targetId, _key, _lastClicked, _wasClicked, _strength) = (null, null, null, false, 1);
        StartOver();
    }

    private void StartOver() {
        (_start, _steering) = (null, 0);
        _exits.Clear();
    }
}
