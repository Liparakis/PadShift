using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using PadShift.Core.Settings;
using PadShift.Lab.Dialogs;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Widgets;

/// <summary>What helps the pointer, in any mix. Focusing one shows what it does, pressing it turns it on or off.</summary>
internal sealed class MovementWidget(AppWindow app) : Screen(app) {
    private const string Prefix = "ability:";
    private const double TileWidth = 66;
    private readonly StackPanel _about = new() { Spacing = 1 };
    private readonly AbilityDemo _demo = new();
    private Abilities _shown = Abilities.Jumps;

    public override string Title => Texts.Of("movement.movement");
    public override string FirstFocus => Prefix + Abilities.Magnet;

    public override void Focused(string id) {
        if (id.StartsWith(Prefix, StringComparison.Ordinal))
            Show(Enum.Parse<Abilities>(id[Prefix.Length..]), !App.PrefersStillness);
        else About(Texts.Of("movement.make_it_yours"), Texts.Of("movement.calibrate_it_or_let_it"));
    }

    public override Control Build() {
        foreach (var kept in new Control[] { _demo, _about }) (kept.Parent as Panel)?.Children.Remove(kept);
        Show(_shown, false);
        var tune = new ActionButton(
            "tune", ButtonLook.Part, Theme, new IconView(Icons.Tune, 26, 1.7), () => App.Open(new TuneDialog(App)),
            Texts.Of("movement.make_it_yours")
        ) {
            Width = TileWidth, Height = 42, CornerRadius = new CornerRadius(14)
        };
        return Column(5, _demo, _about, Row(6, [.. AbilityTexts.All.Select(BuildTile), tune]));
    }

    private ActionButton BuildTile(Abilities ability) {
        var isOn = App.Library.Current.Abilities.HasFlag(ability);
        var (lines, solid) = ability switch {
            Abilities.Magnet => (Icons.Magnetic, Icons.MagneticSolid),
            Abilities.Slowdown => (Icons.Slowdown, null),
            _ => (Icons.Hybrid, Icons.HybridSolid)
        };
        var tile = new ActionButton(
            Prefix + ability, ButtonLook.Part, Theme, Mark(new IconView(lines, 24, 1.7, solid), isOn),
            () => Toggle(ability), Texts.Of(isOn ? "common.is_on" : "common.is_off", AbilityTexts.NameOf(ability))
        ) {
            IsChosen = isOn, Width = TileWidth, Height = 42, CornerRadius = new CornerRadius(14)
        };
        return tile;
    }

    // The bar shows the state by shape, not only by brightness.
    private StackPanel Mark(IconView icon, bool isOn) {
        var bar = new Border {
            Width = 18, Height = 3, CornerRadius = new CornerRadius(1.5),
            HorizontalAlignment = HorizontalAlignment.Center, Opacity = isOn ? 1 : 0, Background = Theme.Accent
        };
        icon.Opacity = isOn ? 1 : 0.5;
        return Column(3, icon, bar);
    }

    private void Show(Abilities ability, bool isMoving) {
        _shown = ability;
        _demo.Show(ability, isMoving);
        About(
            AbilityTexts.NameOf(ability), AbilityTexts.Describe(ability), App.Library.Current.Abilities.HasFlag(ability)
        );
    }

    private void About(string name, string description, bool isOn = false) {
        var heading = Row(8, Heading(name, 19));
        if (isOn) heading.Children.Add(new IconView(Icons.Tick, 16, 2.6));
        _about.Children.Clear();
        _about.Children.AddRange([heading, Text(description, 13.5, Theme.Quiet)]);
    }

    private void Toggle(Abilities ability) {
        App.Library.Change(
            AbilityTexts.NameOf(ability), p => p with { Abilities = p.Abilities ^ ability }
        );
    }
}
