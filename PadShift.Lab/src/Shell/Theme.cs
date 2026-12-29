using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Styling;

namespace PadShift.Lab.Shell;

/// <summary>Colors of PadShift's own window. The name is saved, so it must not change.</summary>
/// <param name="Highlight">Only for what is on, chosen, or focused, so it always means something.</param>
/// <param name="Variant">The matching look for the window buttons and scroll bars.</param>
/// <param name="AccentHue">What the user picked. See <see cref="AccentColor" />.</param>
/// <param name="IsGlass">Whether what is behind shows through.</param>
internal sealed record Theme(
    string Name,
    Color Background,
    Color Foreground,
    Color Highlight,
    ThemeVariant Variant,
    int AccentHue,
    bool IsGlass
) {
    /// <summary>What it was made from.</summary>
    public required SkinDefinition Definition { get; init; }

    /// <summary>The shapes, as round as the skin wants them.</summary>
    public Style Style { get => field.Rounded(Definition.Roundness / 100.0); init; } = Style.Default;

    /// <summary>Quieter text. An opacity instead of a color, so it also fits an inverted button.</summary>
    public const double Quiet = 0.74;

    private static readonly Color Bright = Color.Parse("#FAFAFA");
    private static readonly Color Dark = Color.Parse("#101014");

    public static IReadOnlyList<Theme> All { get; } =
        [Of("Void", AccentColor.Default, true), Of("Light", AccentColor.Default, false)];

    public IBrush Paper { get; } = new ImmutableSolidColorBrush(Background);
    public IBrush Ink { get; } = new ImmutableSolidColorBrush(Foreground);
    public IBrush Accent { get; } = new ImmutableSolidColorBrush(Highlight);

    /// <summary>Text and symbols on the accent.</summary>
    public IBrush OnAccent { get; } = new ImmutableSolidColorBrush(On(Highlight));

    // Layers, so nothing that can be pressed is as black as the window: screens, buttons, and the button under the
    // outline.
    /// <summary>Behind a screen that opens over the window.</summary>
    public IBrush Panel => IsDark ? new ImmutableSolidColorBrush(Mix(0.07), IsGlass ? 0.8 : 1) :
        IsGlass ? new ImmutableSolidColorBrush(Background, 0.86) : Paper;

    /// <summary>Behind everything that can be pressed.</summary>
    public IBrush Raised => new ImmutableSolidColorBrush(Mix(IsDark ? 0.145 : 0.06));

    /// <summary>Behind what is focused.</summary>
    public IBrush Hover => new ImmutableSolidColorBrush(Mix(IsDark ? 0.23 : 0.12));

    /// <summary>Behind what is on, and behind the tab or row that the rest of the screen is about.</summary>
    public IBrush Open => new ImmutableSolidColorBrush(Lerp(Mix(IsDark ? 0.07 : 0), Highlight, IsDark ? 0.27 : 0.16));

    /// <summary>Nothing, but it fades to the other layers without a flash.</summary>
    public IBrush Clear => new ImmutableSolidColorBrush(Mix(0.145), 0);

    public IBrush Line { get; } = new ImmutableSolidColorBrush(Foreground, 0.16);
    public IBrush Edge { get; } = new ImmutableSolidColorBrush(Foreground, 0.6);

    public bool IsDark => Variant == ThemeVariant.Dark;

    /// <summary>Over the blurred wallpaper. Enough to keep text readable on any of them.</summary>
    public IBrush Veil => new ImmutableSolidColorBrush(
        Background, IsDark ? 0.95 - 0.35 * Definition.Glass / 100 : 0.98 - 0.25 * Definition.Glass / 100
    );

    /// <summary>What can be read best on a color: nearly black, or white.</summary>
    public static Color On(Color color) {
        return AccentColor.Contrast(Dark, color) >= AccentColor.Contrast(Colors.White, color)
            ? Dark : Colors.White;
    }

    /// <summary>Corners of this radius, as round as the skin wants them.</summary>
    public CornerRadius Round(double radius) {
        return new CornerRadius(radius * Definition.Roundness / 100);
    }

    /// <summary>An opaque shade between the background (0) and the foreground (1), slightly warmed by the
    /// accent.</summary>
    public Color Mix(double amount) {
        return Lerp(Lerp(Background, Foreground, amount), Highlight, amount > 0 ? 0.03 : 0);
    }

    /// <summary>The theme with this name and look, or the usual value for what is missing or unknown.</summary>
    public static Theme Of(string? name, int? accent, bool? isGlass) {
        var (hue, glass) = (accent is { } a && AccentColor.IsValid(a) ? a : AccentColor.Default, isGlass ?? true);
        return Of(SkinDefinition.BuiltIn(name != "Light", hue, glass));
    }

    public static Theme Of(SkinDefinition skin) {
        var ground = skin.Tint == AccentColor.Neutral ? skin.IsDark ? Colors.Black : Colors.White
            : new HslColor(1, skin.Tint, 0.55, skin.IsDark ? 0.055 : 0.955).ToRgb();
        return new Theme(
            skin.IsDark ? "Void" : "Light", ground, skin.IsDark ? Bright : Dark,
            AccentColor.Of(skin.Accent, skin.IsDark, ground), skin.IsDark ? ThemeVariant.Dark : ThemeVariant.Light,
            skin.Accent, skin.Backdrop != Backdrop.None
        ) { Definition = skin };
    }

    private static Color Lerp(Color from, Color to, double part) {
        return Color.FromRgb(Blend(from.R, to.R), Blend(from.G, to.G), Blend(from.B, to.B));

        byte Blend(byte a, byte b) {
            return (byte) Math.Round(double.Lerp(a, b, part));
        }
    }
}
