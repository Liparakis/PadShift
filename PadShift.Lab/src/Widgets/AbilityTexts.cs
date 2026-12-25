using PadShift.Core.Settings;

namespace PadShift.Lab.Widgets;

/// <summary>What the abilities are called, in the window and in the overlay.</summary>
internal static class AbilityTexts
{
    public static readonly Abilities[] All = [Abilities.Magnet, Abilities.Slowdown, Abilities.Jumps];

    public static string NameOf(Abilities ability) => ability switch
    {
        Abilities.Magnet => "Snap to items",
        Abilities.Slowdown => "Slow near items",
        Abilities.Jumps => "Jump with the D-pad",
        _ => "Free pointer",
    };

    public static string Describe(Abilities ability) => ability switch
    {
        Abilities.Magnet => "Items pull the pointer in",
        Abilities.Slowdown => "The pointer eases off near items",
        Abilities.Jumps => "The D-pad goes from item to item",
        _ => "The stick moves freely",
    };
}
