using System.Globalization;
using PadShift.Core.Input;

namespace PadShift.Core.Settings;

/// <summary>The kinds of things a profile sets, in the order they are listed.</summary>
public enum PartKind {
    Ability,
    Parameter,
    MenuPlace,
    SecondMenuPlace,
    Layout,
    Button,
    Gesture,
    Combo
}

/// <summary>One thing a profile sets by itself.</summary>
/// <param name="Id">Which one of its kind, by the ID that profiles are saved with.</param>
public readonly record struct ProfilePart(PartKind Kind, string Id);

/// <summary>Compares profiles part by part, and moves single parts from one to another. Pure functions.</summary>
public static class ProfileParts {
    // Who plays which role only fits together as a whole.
    private static readonly ProfilePart Layout = new(PartKind.Layout, "layout");

    public static IReadOnlyList<ProfilePart> Differences(LabConfiguration one, LabConfiguration other) {
        var parts = new List<ProfilePart>();
        var changed = one.Abilities ^ other.Abilities;
        parts.AddRange(
            Enum.GetValues<Abilities>().Where(a => a != Abilities.None && changed.HasFlag(a))
                .Select(a => new ProfilePart(PartKind.Ability, a.ToString()))
        );
        parts.AddRange(
            ParameterCatalog.All.Where(p => p.Get(one.Settings) != p.Get(other.Settings))
                            .Select(p => new ProfilePart(PartKind.Parameter, p.Id))
        );
        parts.AddRange(Places(PartKind.MenuPlace, one.Settings.Menu, other.Settings.Menu));
        parts.AddRange(Places(PartKind.SecondMenuPlace, one.Settings.SecondMenu, other.Settings.SecondMenu));
        var (a, b) = (one.Settings.Controls, other.Settings.Controls);
        if (a.Equals(b)) return parts;
        if (PadControls.All.Any(c => a.RoleOf(c) != b.RoleOf(c))) parts.Add(Layout);
        parts.AddRange(
            Changed(Buttons(a), Buttons(b)).Order().Select(c => new ProfilePart(PartKind.Button, PadControls.IdOf(c)))
        );
        parts.AddRange(
            Changed(Gestures(a), Gestures(b)).OrderBy(g => g.Control).ThenBy(g => g.Kind)
                                             .Select(g => new ProfilePart(PartKind.Gesture, g.Id))
        );
        parts.AddRange(
            Changed(Combos(a), Combos(b)).OrderBy(c => c.Id, StringComparer.Ordinal)
                                         .Select(c => new ProfilePart(PartKind.Combo, c.Id))
        );
        return parts;
    }

    /// <summary>Copies parts from another profile. Buttons stay as they are when the parts do not fit together there.</summary>
    public static LabConfiguration Take(
        LabConfiguration into,
        LabConfiguration from,
        IReadOnlyCollection<ProfilePart> parts
    ) {
        var (abilities, settings) = (into.Abilities, into.Settings);
        foreach (var (kind, id) in parts) {
            if (kind == PartKind.Ability && Enum.Parse<Abilities>(id) is var ability)
                abilities = (abilities & ~ability) | (from.Abilities & ability);
            else if (kind == PartKind.Parameter && ParameterCatalog.Find(id) is { } parameter)
                settings = parameter.Set(settings, parameter.Get(from.Settings));
            else if (kind == PartKind.MenuPlace)
                settings = settings with { Menu = TakePlace(settings.Menu, from.Settings.Menu, id) };
            else if (kind == PartKind.SecondMenuPlace)
                settings = settings with { SecondMenu = TakePlace(settings.SecondMenu, from.Settings.SecondMenu, id) };
        }

        return into with {
            Abilities = abilities,
            Settings = settings with { Controls = Take(settings.Controls, from.Settings.Controls, parts) }
        };
    }

    /// <summary>Gives a profile what changed in the one it follows, except where it had something of its own.</summary>
    public static LabConfiguration Follow(LabConfiguration follower, LabConfiguration before, LabConfiguration after) {
        var own = Differences(follower, before).ToHashSet();
        return Take(follower, after, [.. Differences(before, after).Where(p => !own.Contains(p))]);
    }

    private static IEnumerable<ProfilePart> Places(PartKind kind, QuickMenuLayout one, QuickMenuLayout other) {
        return Enumerable.Range(0, QuickMenuLayout.Places).Where(i => one.Actions[i] != other.Actions[i])
                         .Select(i => new ProfilePart(kind, i.ToString(CultureInfo.InvariantCulture)));
    }

    private static QuickMenuLayout TakePlace(QuickMenuLayout into, QuickMenuLayout from, string id) {
        var place = int.Parse(id, CultureInfo.InvariantCulture);
        return into.With(place, from.Actions[place]);
    }

    private static ControlMap Take(ControlMap into, ControlMap from, IReadOnlyCollection<ProfilePart> parts) {
        if (!parts.Any(p => p.Kind >= PartKind.Layout)) return into;
        var roles = parts.Contains(Layout) ? from : into;
        var (buttons, gestures, combos) = (Buttons(into), Gestures(into), Combos(into));
        foreach (var (kind, id) in parts) {
            if (kind == PartKind.Button && PadControls.Find(id) is { } control) Copy(buttons, Buttons(from), control);
            else if (kind == PartKind.Gesture && PadGesture.Find(id) is { } gesture)
                Copy(gestures, Gestures(from), gesture);
            else if (kind == PartKind.Combo && PadCombo.Find(id) is { } combo) Copy(combos, Combos(from), combo);
        }

        return ControlMap.FromChanges(
            PadControls.All.Where(c => roles.RoleOf(c) != c).ToDictionary(c => c, roles.RoleOf), buttons, gestures,
            combos
        ) ?? into;
    }

    private static Dictionary<PadControl, string> Buttons(ControlMap map) {
        return map.Actions.ToDictionary(a => a.Control, a => a.Action);
    }

    private static Dictionary<PadGesture, string> Gestures(ControlMap map) {
        return map.Gestures.ToDictionary(g => g.Gesture, g => g.Action);
    }

    private static Dictionary<PadCombo, string> Combos(ControlMap map) {
        return map.Combos.ToDictionary(c => c.Combo, c => c.Action);
    }

    private static IEnumerable<T> Changed<T>(Dictionary<T, string> one, Dictionary<T, string> other)
        where T : notnull {
        return one.Keys.Union(other.Keys).Where(k => one.GetValueOrDefault(k) != other.GetValueOrDefault(k));
    }

    private static void Copy<T>(Dictionary<T, string> into, Dictionary<T, string> from, T key) where T : notnull {
        if (from.TryGetValue(key, out var action)) into[key] = action;
        else into.Remove(key);
    }
}
