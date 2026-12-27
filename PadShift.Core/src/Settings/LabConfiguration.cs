using System.Text.Json;
using System.Text.Json.Serialization;
using PadShift.Core.Actions;
using PadShift.Core.Input;

namespace PadShift.Core.Settings;

/// <summary>A saved experiment. Unknown parameters are kept so an older build cannot erase them.</summary>
public sealed record LabConfiguration(string Name, Abilities Abilities, LabSettings Settings) {
    /// <summary>Whether it takes over changes to the Default profile, except where it has its own. Never shared.</summary>
    public bool Follows { get; init; }

    public IReadOnlyDictionary<string, double> Unknown { get; init; } = new Dictionary<string, double>();
}

public sealed class ConfigurationFormatException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Reads and writes the versioned JSON format for saved experiments.</summary>
/// <remarks>
///     Version 2 added "controls": the role of each remapped control. Version 3 added directions, stick clicks,
///     and extra buttons to it. Version 4 added "actions", the ID of the custom action of a control, and extra buttons
///     above the sixth. Older files stay valid as they are, and a profile that needs neither is still written as version
///     3,
///     so older builds can read it and its share code stays the same. Version 5 added "abilities", for mixes that have no
///     "model" name. The "aim" model and its values were removed. A file with them is read as the hybrid model.
///     Version 6 added "menu", the action IDs of the quick menu clockwise from the top, and the actions of PadShift
///     itself.
///     Version 7 added "gestures", the action of each <see cref="PadGesture" /> by its ID.
///     Version 8 added "combos", the action of each <see cref="PadCombo" /> by its ID. A "together" gesture, two buttons
///     in any
///     order, was removed. It is read as two combos, one for each order.
///     Version 9 added "secondMenu", the actions of the second wheel in the same order.
///     "follows" needs no version of its own. An older build leaves it out and keeps the values.
/// </remarks>
public static class ConfigurationFormat {
    public const int Version = 9;
    private const int VersionWithoutSecondMenu = 8;
    private const int VersionWithoutCombos = 7;
    private const int VersionWithoutGestures = 6;
    private const int VersionWithoutMenu = 5;
    private const int VersionWithoutAbilities = 4;
    private const string RemovedPair = "together:";
    private const int VersionWithoutActions = 3;
    private const int ExtrasBeforeVersion4 = 6;
    private static readonly string[] RemovedValues = ["aim.", "button.together"];

    private static readonly JsonSerializerOptions Options = new() {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private static readonly JsonSerializerOptions Compact = new(Options) { WriteIndented = false };

    public static string Write(LabConfiguration configuration) {
        return Write(configuration, ParameterCatalog.All, Options);
    }

    /// <summary>The shortest file that reads back as the same profile while the defaults stay the same.</summary>
    internal static string WriteChanges(LabConfiguration configuration) {
        return Write(
            configuration with { Follows = false },
            ParameterCatalog.All.Where(p => p.Get(configuration.Settings) != p.Default), Compact
        );
    }

    private static string Write(
        LabConfiguration configuration,
        IEnumerable<Parameter> parameters,
        JsonSerializerOptions options
    ) {
        var values = new SortedDictionary<string, double>(StringComparer.Ordinal);
        foreach (var (id, value) in configuration.Unknown) values[id] = value;
        foreach (var parameter in parameters) values[parameter.Id] = parameter.Get(configuration.Settings);
        var map = configuration.Settings.Controls;
        var last = PadControls.Extra(ExtrasBeforeVersion4);
        var isNew = map.Actions.Count > 0 || PadControls.All.Any(c => c > last && map.RoleOf(c) != c);
        var model = AbilityNames.ModelOf(configuration.Abilities);
        var menu = configuration.Settings.Menu.Equals(QuickMenuLayout.Default)
            ? null
            : configuration.Settings.Menu.Actions;
        var second = configuration.Settings.SecondMenu.Equals(QuickMenuLayout.SecondDefault)
            ? null
            : configuration.Settings.SecondMenu.Actions;
        var needsMenu = menu is not null || map.Actions.Any(a => !CustomAction.IsId(a.Action));
        return JsonSerializer.Serialize(
            new Document(
                second is not null ? Version :
                map.Combos.Count > 0 ? VersionWithoutSecondMenu :
                map.Gestures.Count > 0 ? VersionWithoutCombos :
                needsMenu ? VersionWithoutGestures :
                model is null ? VersionWithoutMenu :
                isNew ? VersionWithoutAbilities : VersionWithoutActions, configuration.Name, model, values,
                Write(PadControls.All.Where(c => map.RoleOf(c) != c), c => PadControls.IdOf(map.RoleOf(c))),
                Write(map.Actions.Select(a => a.Control), c => map.ActionOf(c)!),
                model is null ? AbilityNames.Of(configuration.Abilities) : null, menu, second,
                map.Gestures.Count == 0
                    ? null
                    : new SortedDictionary<string, string>(
                        map.Gestures.ToDictionary(g => g.Gesture.Id, g => g.Action), StringComparer.Ordinal
                    ),
                map.Combos.Count == 0
                    ? null
                    : new SortedDictionary<string, string>(
                        map.Combos.ToDictionary(c => c.Combo.Id, c => c.Action), StringComparer.Ordinal
                    ),
                configuration.Follows ? true : null
            ), options
        );
    }

    private static SortedDictionary<string, string>? Write(
        IEnumerable<PadControl> controls,
        Func<PadControl, string> value
    ) {
        var changed = controls.ToDictionary(PadControls.IdOf, value);
        return changed.Count == 0 ? null : new SortedDictionary<string, string>(changed, StringComparer.Ordinal);
    }

    private static ControlMap ReadControls(
        SortedDictionary<string, string>? saved,
        SortedDictionary<string, string>? savedActions,
        SortedDictionary<string, string>? savedGestures,
        SortedDictionary<string, string>? savedCombos
    ) {
        var actions = new Dictionary<PadControl, string>();
        foreach (var (control, action) in savedActions ?? []) {
            if (PadControls.Find(control) is not { } from || !BuiltInActions.IsActionId(action))
                throw new ConfigurationFormatException(Texts.Of("lab_configuration.the_action_of_is_not", control));
            actions[from] = action;
        }

        var changes = new Dictionary<PadControl, PadControl>();
        foreach (var (control, role) in saved ?? []) {
            if (PadControls.Find(control) is not { } from || PadControls.Find(role) is not { } to) {
                throw new ConfigurationFormatException(
                    Texts.Of("lab_configuration.unknown_control_or_role", control, role)
                );
            }

            changes[from] = to;
        }

        var gestures = new Dictionary<PadGesture, string>();
        var combos = new Dictionary<PadCombo, string>();
        foreach (var (id, action) in savedGestures ?? []) {
            if (id.StartsWith(RemovedPair, StringComparison.Ordinal)) {
                if (PadCombo.Find(id[RemovedPair.Length..]) is not { Buttons: [var one, var other] } pair ||
                    one > other || !BuiltInActions.IsActionId(action))
                    throw new ConfigurationFormatException(Texts.Of("lab_configuration.the_gesture_is_not_valid", id));
                combos[pair] = combos[PadCombo.Of([other, one])!] = action;
                continue;
            }

            if (PadGesture.Find(id) is not { } gesture || !BuiltInActions.IsActionId(action))
                throw new ConfigurationFormatException(Texts.Of("lab_configuration.the_gesture_is_not_valid", id));
            gestures[gesture] = action;
        }

        foreach (var (id, action) in savedCombos ?? []) {
            if (PadCombo.Find(id) is not { } combo || !BuiltInActions.IsActionId(action))
                throw new ConfigurationFormatException(Texts.Of("lab_configuration.the_combo_is_not_valid", id));
            combos[combo] = action;
        }

        return ControlMap.FromChanges(changes, actions, gestures, combos) ??
               throw new ConfigurationFormatException(Texts.Of("lab_configuration.the_remapped_controls_do_not"));
    }

    private static QuickMenuLayout ReadMenu(IReadOnlyList<string?>? saved, QuickMenuLayout usual) {
        if (saved is null) return usual;
        if (!saved.All(a => a is null || BuiltInActions.IsActionId(a)))
            throw new ConfigurationFormatException(Texts.Of("lab_configuration.the_quick_menu_has_an"));
        return QuickMenuLayout.From(saved) ?? throw new ConfigurationFormatException(
            Texts.Of("lab_configuration.the_quick_menu_needs_places", QuickMenuLayout.Places)
        );
    }

    public static LabConfiguration Read(string json) {
        Document? document;
        try {
            document = JsonSerializer.Deserialize<Document>(json, Options);
        } catch (JsonException e) {
            throw new ConfigurationFormatException(Texts.Of("lab_configuration.the_file_is_not_a"), e);
        }

        if (document is null || document.Version < 1)
            throw new ConfigurationFormatException(Texts.Of("lab_configuration.the_file_has_no_format"));
        if (document.Version > Version) {
            throw new ConfigurationFormatException(
                Texts.Of("lab_configuration.the_file_uses_format_this", document.Version, Version)
            );
        }

        var abilities = (document.Abilities is { } names
                            ? AbilityNames.From(names)
                            : AbilityNames.FromModel(document.Model))
                        ?? throw new ConfigurationFormatException(Texts.Of("lab_configuration.the_file_uses_a_way"));

        var settings = LabSettings.Default with {
            Controls = ReadControls(document.Controls, document.Actions, document.Gestures, document.Combos),
            Menu = ReadMenu(document.Menu, QuickMenuLayout.Default),
            SecondMenu = ReadMenu(document.SecondMenu, QuickMenuLayout.SecondDefault)
        };
        var unknown = new Dictionary<string, double>();
        foreach (var (id, value) in document.Parameters ?? []) {
            if (ParameterCatalog.Find(id) is { } parameter) settings = parameter.Apply(settings, value);
            else if (!RemovedValues.Any(r => id.StartsWith(r, StringComparison.Ordinal))) unknown[id] = value;
        }

        return new LabConfiguration(document.Name ?? Texts.Of("lab_configuration.unnamed"), abilities, settings)
            { Unknown = unknown, Follows = document.Follows == true };
    }

    private sealed record Document(
        int Version,
        string? Name,
        string? Model,
        SortedDictionary<string, double>? Parameters,
        SortedDictionary<string, string>? Controls,
        SortedDictionary<string, string>? Actions,
        List<string>? Abilities,
        IReadOnlyList<string?>? Menu,
        IReadOnlyList<string?>? SecondMenu,
        SortedDictionary<string, string>? Gestures,
        SortedDictionary<string, string>? Combos,
        bool? Follows
    );
}
