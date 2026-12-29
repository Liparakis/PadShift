using PadShift.Core.Actions;
using PadShift.Core.Input;

namespace PadShift.Core.Settings;

/// <summary>
///     What lies in each direction of the quick menu, by action ID, clockwise from the top. Immutable, with value
///     equality.
/// </summary>
public sealed class QuickMenuLayout : IEquatable<QuickMenuLayout> {
    /// <summary>As many directions as a thumb can tell apart without looking.</summary>
    public const int Places = EightWays.Count;

    // Stands for an empty place in the text of a wheel.
    private const string None = "-";

    private readonly string?[] _actions;

    private QuickMenuLayout(string?[] actions) {
        _actions = actions;
    }

    /// <summary>Opposites lie opposite each other. Share codes rely on it, see <see cref="ShareCode" />.</summary>
    public static QuickMenuLayout Default { get; } = new(
        [
            "padshift:volume_up", "padshift:play_pause", "padshift:next_track", "padshift:screenshot",
            "padshift:volume_down", "padshift:show_desktop", "padshift:previous_track", "padshift:mute_microphone"
        ]
    );

    /// <summary>For the second wheel. Share codes rely on this one too.</summary>
    public static QuickMenuLayout SecondDefault { get; } = new(
        [
            "padshift:copy", "padshift:new_tab", "padshift:redo", "padshift:find",
            "padshift:paste", "padshift:close_tab", "padshift:undo", "padshift:select_all"
        ]
    );

    public static QuickMenuLayout Empty { get; } = new(new string?[Places]);

    public IReadOnlyList<string?> Actions => _actions;

    public bool Equals(QuickMenuLayout? other) {
        return other is not null && _actions.AsSpan().SequenceEqual(other._actions);
    }

    /// <summary>Returns null when there are too few or too many places.</summary>
    public static QuickMenuLayout? From(IReadOnlyList<string?> actions) {
        return actions.Count == Places ? new QuickMenuLayout([.. actions]) : null;
    }

    /// <summary>Reads what <see cref="ToString" /> wrote. Null when it is no wheel.</summary>
    public static QuickMenuLayout? Parse(string? text) {
        var places = text?.Split(' ', Places + 1).Select(p => p == None ? null : p).ToList();
        return places is not null && places.All(p => p is null || BuiltInActions.IsActionId(p)) ? From(places) : null;
    }

    /// <summary>The IDs with a space between, and a dash for an empty place.</summary>
    public override string ToString() {
        return string.Join(' ', _actions.Select(a => a ?? None));
    }

    public QuickMenuLayout With(int place, string? action) {
        var actions = (string?[]) _actions.Clone();
        actions[place] = action;
        return new QuickMenuLayout(actions);
    }

    public override bool Equals(object? obj) {
        return Equals(obj as QuickMenuLayout);
    }

    public override int GetHashCode() {
        var hash = new HashCode();
        foreach (var action in _actions) hash.Add(action);
        return hash.ToHashCode();
    }
}
