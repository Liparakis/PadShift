namespace PadShift.Core.Settings;

/// <summary>What helps the pointer. The stick always moves it freely, and any mix of these can be added.</summary>
[Flags]
public enum Abilities {
    None = 0,

    /// <summary>Items nearby pull the pointer in.</summary>
    Magnet = 1,

    /// <summary>The pointer slows down as it reaches an item.</summary>
    Slowdown = 2,

    /// <summary>The D-pad jumps from item to item. Without it the D-pad sends arrow keys.</summary>
    Jumps = 4
}

/// <summary>The saved names of abilities. They must not change.</summary>
internal static class AbilityNames {
    // Aiming was removed. Jumps are the closest to it.
    private const string RemovedModel = "aim";

    // Files up to version 4 name one of these mixes. They are still written that way, so older builds can read them
    // and share codes stay the same.
    private static readonly (string Name, Abilities Mix)[] Models = [
        ("cursor", Abilities.None), ("magnetic", Abilities.Magnet | Abilities.Slowdown | Abilities.Jumps),
        ("hybrid", Abilities.Jumps)
    ];

    private static readonly (string Name, Abilities Ability)[] Each =
        [("magnet", Abilities.Magnet), ("slowdown", Abilities.Slowdown), ("jumps", Abilities.Jumps)];

    public static string? ModelOf(Abilities mix) {
        return Array.Find(Models, m => m.Mix == mix).Name;
    }

    public static Abilities? FromModel(string? name) {
        return string.Equals(name, RemovedModel, StringComparison.OrdinalIgnoreCase)
            ? Abilities.Jumps
            : Array.FindIndex(Models, m => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) is >= 0 and var i
                ? Models[i].Mix
                : null;
    }

    public static List<string> Of(Abilities mix) {
        return [.. Each.Where(e => mix.HasFlag(e.Ability)).Select(e => e.Name)];
    }

    public static Abilities? From(IEnumerable<string> names) {
        var mix = Abilities.None;
        foreach (var name in names) {
            var i = Array.FindIndex(Each, e => e.Name == name);
            if (i < 0) return null;
            mix |= Each[i].Ability;
        }

        return mix;
    }
}
