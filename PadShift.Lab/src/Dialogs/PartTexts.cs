using PadShift.Core.Input;
using PadShift.Core.Settings;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;
using System.Globalization;

namespace PadShift.Lab.Dialogs;

/// <summary>What the parts of a profile are called, and what each is set to.</summary>
internal static class PartTexts
{
    public static string Name(AppWindow app, ProfilePart part) => part.Kind switch
    {
        PartKind.Ability => AbilityTexts.NameOf(Enum.Parse<Abilities>(part.Id)),
        PartKind.Parameter => ParameterCatalog.Find(part.Id) is { } p ? $"{p.Group}: {p.Label}" : part.Id,
        PartKind.MenuPlace => $"Quick menu, {QuickMenuDialog.WayOf(PlaceOf(part)).ToLowerInvariant()}",
        PartKind.SecondMenuPlace => $"Second wheel, {QuickMenuDialog.WayOf(PlaceOf(part)).ToLowerInvariant()}",
        PartKind.Layout => "Swapped buttons",
        PartKind.Button => $"Press {ButtonNames.Of(PadControls.Find(part.Id)!.Value, app.Library.Shown)}",
        PartKind.Gesture => ButtonNames.Of(PadGesture.Find(part.Id)!.Value, app.Library.Shown),
        _ => ButtonNames.Of(PadCombo.Find(part.Id)!, app.Library.Shown),
    };

    public static string Value(AppWindow app, ProfilePart part, LabConfiguration profile)
    {
        var controls = profile.Settings.Controls;
        return part.Kind switch
        {
            PartKind.Ability => profile.Abilities.HasFlag(Enum.Parse<Abilities>(part.Id)) ? "on" : "off",
            PartKind.Parameter => ParameterCatalog.Find(part.Id) is { } p ? ValueOf(p, p.Get(profile.Settings)) : "",
            PartKind.MenuPlace => Action(profile.Settings.Menu.Actions[PlaceOf(part)], "empty"),
            PartKind.SecondMenuPlace => Action(profile.Settings.SecondMenu.Actions[PlaceOf(part)], "empty"),
            PartKind.Layout => PadControls.All.Count(c => !PadControls.IsExtra(c) && controls.RoleOf(c) != c) is > 0 and var count ? $"{count} buttons" : "none",
            PartKind.Button => Action(controls.ActionOf(PadControls.Find(part.Id)!.Value), "its usual job"),
            PartKind.Gesture => Action(controls.ActionOf(PadGesture.Find(part.Id)!.Value), "its usual job"),
            _ => Action(controls.ActionOf(PadCombo.Find(part.Id)!), "nothing"),
        };

        string Action(string? id, string none) => id is null ? none : app.Actions.NameOf(id);
    }

    private static int PlaceOf(ProfilePart part) => int.Parse(part.Id, CultureInfo.InvariantCulture);

    private static string ValueOf(Parameter parameter, double value) =>
        parameter.IsSwitch ? value > 0 ? "on" : "off" : string.Create(CultureInfo.InvariantCulture, $"{value:0.##} {parameter.Unit}").TrimEnd();
}
