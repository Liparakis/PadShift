using PadShift.Core.Settings;

namespace PadShift.Lab.Widgets;

/// <summary>What the abilities are called, in the window and in the overlay.</summary>
internal static class AbilityTexts {
    public static readonly Abilities[] All = [Abilities.Magnet, Abilities.Slowdown, Abilities.Jumps];

    public static string NameOf(Abilities ability) {
        return ability switch {
            Abilities.Magnet => Texts.Of("ability.magnet"),
            Abilities.Slowdown => Texts.Of("ability.slow_near_items"),
            Abilities.Jumps => Texts.Of("ability.d_pad_jumps"),
            _ => Texts.Of("ability.free_pointer")
        };
    }

    public static string Describe(Abilities ability) {
        return ability switch {
            Abilities.Magnet => Texts.Of("ability.items_pull_the_pointer_in"),
            Abilities.Slowdown => Texts.Of("ability.the_pointer_eases_off_near"),
            Abilities.Jumps => Texts.Of("ability.the_d_pad_goes_from"),
            _ => Texts.Of("ability.the_stick_moves_freely")
        };
    }
}
