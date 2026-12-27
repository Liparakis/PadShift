using System.Globalization;
using PadShift.Core.Input;
using PadShift.Core.Settings;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Dialogs;

/// <summary>What the parts of a profile are called, and what each is set to.</summary>
internal static class PartTexts {
    public static string Name(AppWindow app, ProfilePart part) {
        return part.Kind switch {
            PartKind.Ability => AbilityTexts.NameOf(Enum.Parse<Abilities>(part.Id)),
            PartKind.Parameter => ParameterCatalog.Find(part.Id) is { } p ? $"{p.Group}: {p.Label}" : part.Id,
            PartKind.MenuPlace => Texts.Of("part.quick_menu", QuickMenuDialog.WayOf(PlaceOf(part)).ToLowerInvariant()),
            PartKind.SecondMenuPlace => Texts.Of(
                "part.second_wheel", QuickMenuDialog.WayOf(PlaceOf(part)).ToLowerInvariant()
            ),
            PartKind.Layout => Texts.Of("part.swapped_buttons"),
            PartKind.Button => Texts.Of(
                "part.press", ButtonNames.Of(PadControls.Find(part.Id)!.Value, app.Library.Shown)
            ),
            PartKind.Gesture => ButtonNames.Of(PadGesture.Find(part.Id)!.Value, app.Library.Shown),
            _ => ButtonNames.Of(PadCombo.Find(part.Id)!, app.Library.Shown)
        };
    }

    public static string Value(AppWindow app, ProfilePart part, LabConfiguration profile) {
        var controls = profile.Settings.Controls;
        return part.Kind switch {
            PartKind.Ability => profile.Abilities.HasFlag(Enum.Parse<Abilities>(part.Id))
                ? Texts.Of("common.on_word")
                : Texts.Of("common.off_word"),
            PartKind.Parameter => ParameterCatalog.Find(part.Id) is { } p ? ValueOf(p, p.Get(profile.Settings)) : "",
            PartKind.MenuPlace => Action(profile.Settings.Menu.Actions[PlaceOf(part)], Texts.Of("part.empty")),
            PartKind.SecondMenuPlace => Action(
                profile.Settings.SecondMenu.Actions[PlaceOf(part)], Texts.Of("part.empty")
            ),
            PartKind.Layout =>
                PadControls.All.Count(c => !PadControls.IsExtra(c) && controls.RoleOf(c) != c) is > 0 and var count
                    ? Texts.Of("part.buttons", count)
                    : Texts.Of("part.none"),
            PartKind.Button => Action(
                controls.ActionOf(PadControls.Find(part.Id)!.Value), Texts.Of("part.its_usual_job")
            ),
            PartKind.Gesture => Action(
                controls.ActionOf(PadGesture.Find(part.Id)!.Value), Texts.Of("part.its_usual_job")
            ),
            _ => Action(controls.ActionOf(PadCombo.Find(part.Id)!), Texts.Of("part.nothing"))
        };

        string Action(string? id, string none) {
            return id is null ? none : app.Actions.NameOf(id);
        }
    }

    private static int PlaceOf(ProfilePart part) {
        return int.Parse(part.Id, CultureInfo.InvariantCulture);
    }

    private static string ValueOf(Parameter parameter, double value) {
        return parameter.IsSwitch
            ? Texts.Of(value > 0 ? "common.on_word" : "common.off_word")
            : string.Create(CultureInfo.InvariantCulture, $"{value:0.##} {parameter.Unit}").TrimEnd();
    }
}
