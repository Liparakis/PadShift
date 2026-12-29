using PadShift.Core.Settings;

namespace PadShift.Core.Actions;

/// <summary>What a custom action does. The names are saved in lower case, so they must never change.</summary>
public enum ActionKind {
    /// <summary>Presses a key combination once.</summary>
    Keys,

    /// <summary>Opens a program, file, folder or link.</summary>
    Open,

    /// <summary>Runs other actions one after the other. See <see cref="ActionSequence" />.</summary>
    Sequence,

    /// <summary>Opens a wheel of other actions. See <see cref="QuickMenuLayout" />.</summary>
    Wheel,
    Cmd,
    Bash,
    CSharp
}

/// <summary>Something the user made for a button to do.</summary>
/// <param name="Id">All that a profile stores, so a shared profile can never carry a program or a script.</param>
/// <param name="Target">The keys, such as <c>ctrl+shift+s</c>, what to open, the steps, the slices, or the name of the script file.</param>
/// <remarks>See <c>docs/ACTIONS.md</c>.</remarks>
public sealed record CustomAction(string Id, string Name, ActionKind Kind, string Target) {
    private const string Prefix = "user:action/";
    private const int LongestId = 64;

    /// <summary>The <see cref="Level" /> of a wheel.</summary>
    public const int WheelLevel = 2;

    public bool IsScript => Kind >= ActionKind.Cmd;

    /// <summary>One can only hold others of a lower level, so none can ever hold itself.</summary>
    public int Level => Kind switch { ActionKind.Sequence => 1, ActionKind.Wheel => WheelLevel, _ => 0 };

    /// <summary>The IDs of the actions it holds. Null when it should hold some and cannot be read.</summary>
    public IEnumerable<string>? Parts => Kind switch {
        ActionKind.Sequence => ActionSequence.Parse(Target)?.Steps.Select(s => s.Action),
        ActionKind.Wheel => QuickMenuLayout.Parse(Target)?.Actions.OfType<string>(), _ => []
    };

    /// <summary>The same with other IDs for what it holds.</summary>
    public CustomAction WithParts(Func<string, string> rename) {
        return Kind switch {
            ActionKind.Sequence => this with {
                Target = new ActionSequence(
                    [.. ActionSequence.Parse(Target)!.Steps.Select(s => s with { Action = rename(s.Action) })]
                ).ToString()
            },
            ActionKind.Wheel => this with {
                Target = QuickMenuLayout.From(
                    [.. QuickMenuLayout.Parse(Target)!.Actions.Select(a => a is null ? null : rename(a))]
                )!.ToString()
            },
            _ => this
        };
    }

    /// <summary>Random, so a profile from someone else cannot name an action by guessing.</summary>
    public static string NewId() {
        return Prefix + Guid.NewGuid().ToString("N");
    }

    public static bool IsId(string? id) {
        return id is { Length: <= LongestId } && id.Length > Prefix.Length &&
               id.StartsWith(Prefix, StringComparison.Ordinal)
               && id[Prefix.Length..].All(char.IsAsciiLetterOrDigit);
    }
}
