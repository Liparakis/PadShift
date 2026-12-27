namespace PadShift.Core.Input;

/// <summary>
///     Buttons pressed one after the other while the first one is held. The order matters, and a button after the first
///     can come
///     more than once. The ones between do not have to stay down.
/// </summary>
public sealed class PadCombo : IEquatable<PadCombo> {
    /// <summary>Bounds a profile from outside. Nobody presses more while holding one button.</summary>
    public const int Longest = 16;

    private PadCombo(PadControl[] buttons) {
        Buttons = buttons;
    }

    public IReadOnlyList<PadControl> Buttons { get; }

    /// <summary>The button that is held.</summary>
    public PadControl Starter => Buttons[0];

    /// <summary>Such as "left_bumper+left_trigger+x". Saved in files.</summary>
    public string Id => string.Join('+', Buttons.Select(PadControls.IdOf));

    public bool Equals(PadCombo? other) {
        return other is not null && Buttons.SequenceEqual(other.Buttons);
    }

    /// <returns>Null when nobody can press that: too short or long, a stick, or the held button again.</returns>
    public static PadCombo? Of(IEnumerable<PadControl> buttons) {
        PadControl[] all = [.. buttons.Take(Longest + 1)];
        return all.Length is < 2 or > Longest || !all.All(ControlMap.CanRun) || all.AsSpan(1).Contains(all[0])
            ? null
            : new PadCombo(all);
    }

    /// <summary>Reads an <see cref="Id" />.</summary>
    public static PadCombo? Find(string id) {
        var buttons = id.Split('+', Longest + 2).Select(PadControls.Find).ToList();
        return buttons.Contains(null) ? null : Of(buttons.Select(b => b!.Value));
    }

    internal PadCombo Moved(Func<PadControl, PadControl> to) {
        return new PadCombo([.. Buttons.Select(to)]);
    }

    public override bool Equals(object? obj) {
        return Equals(obj as PadCombo);
    }

    public override int GetHashCode() {
        return Buttons.Aggregate(17, HashCode.Combine);
    }

    public override string ToString() {
        return Id;
    }
}

/// <summary>What can follow after some buttons of a combo.</summary>
internal sealed class ComboNode {
    public string? Action { get; private set; }
    public Dictionary<PadControl, ComboNode> Next { get; } = [];

    /// <summary>All combos by the button that is held.</summary>
    public static Dictionary<PadControl, ComboNode> Build(IEnumerable<(PadCombo Combo, string Action)> combos) {
        var root = new ComboNode();
        foreach (var (combo, action) in combos) {
            var node = root;
            foreach (var button in combo.Buttons) {
                if (!node.Next.TryGetValue(button, out var next)) node.Next.Add(button, next = new ComboNode());
                node = next;
            }

            node.Action = action;
        }

        return root.Next;
    }
}
