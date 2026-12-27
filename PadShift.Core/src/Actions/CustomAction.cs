namespace PadShift.Core.Actions;

/// <summary>What a custom action does. The names are saved in lower case, so they must never change.</summary>
public enum ActionKind {
    /// <summary>Presses a key combination once.</summary>
    Keys,

    /// <summary>Opens a program, file, folder or link.</summary>
    Open,

    /// <summary>Runs other actions one after the other. See <see cref="ActionSequence" />.</summary>
    Sequence,
    Cmd,
    Bash,
    CSharp
}

/// <summary>Something the user made for a button to do.</summary>
/// <param name="Id">All that a profile stores, so a shared profile can never carry a program or a script.</param>
/// <param name="Target">The keys, such as <c>ctrl+shift+s</c>, what to open, the steps, or the name of the script file.</param>
/// <remarks>See <c>docs/ACTIONS.md</c>.</remarks>
public sealed record CustomAction(string Id, string Name, ActionKind Kind, string Target) {
    private const string Prefix = "user:action/";
    private const int LongestId = 64;

    public bool IsScript => Kind >= ActionKind.Cmd;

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
