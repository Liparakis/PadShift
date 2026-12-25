using Avalonia;
using Avalonia.Controls;
using PadShift.Core.Settings;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Widgets;

/// <summary>What helps the pointer, in any mix. Each is a switch with its name beside it.</summary>
internal sealed class MovementWidget(AppWindow app) : Shell.Screen(app)
{
    private const string Prefix = "ability:";

    public override string Title => "Movement";
    public override string FirstFocus => Prefix + Abilities.Magnet;

    public override Control Build()
    {
        var rows = Column(4, [.. AbilityTexts.All.Select(BuildSwitch)]);
        rows.Margin = new Thickness(-10, 0);
        return rows;
    }

    private ActionButton BuildSwitch(Abilities ability) => Switch(Prefix + ability, AbilityTexts.NameOf(ability), App.Library.Current.Abilities.HasFlag(ability),
        () => App.Library.Change(AbilityTexts.NameOf(ability), p => p with { Abilities = p.Abilities ^ ability }));
}
