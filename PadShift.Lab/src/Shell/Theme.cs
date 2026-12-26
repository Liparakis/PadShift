using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Styling;
using PadShift.Lab.Overlay;

namespace PadShift.Lab.Shell;

/// <summary>Colors of PadShift's own window. The name is saved, so it must not change.</summary>
/// <param name="Highlight">Only for what is on, chosen, or focused, so it always means something.</param>
/// <param name="Variant">The matching look for the window buttons and scroll bars.</param>
internal sealed record Theme(string Name, Color Background, Color Foreground, Color Highlight, ThemeVariant Variant)
{
    /// <summary>Quieter text. An opacity instead of a color, so it also fits an inverted button.</summary>
    public const double Quiet = 0.74;

    private static readonly Color Bright = Color.Parse("#FAFAFA");
    private static readonly Color Dark = Color.Parse("#101014");

    public static IReadOnlyList<Theme> All { get; } =
    [
        new("Void", Color.Parse("#000000"), Bright, OverlayPalette.Accent, ThemeVariant.Dark),
        new("Light", Color.Parse("#FFFFFF"), Dark, Color.Parse("#D91C45"), ThemeVariant.Light),
    ];

    public IBrush Paper { get; } = new ImmutableSolidColorBrush(Background);
    public IBrush Ink { get; } = new ImmutableSolidColorBrush(Foreground);
    public IBrush Accent { get; } = new ImmutableSolidColorBrush(Highlight);
    /// <summary>Text and symbols on the accent.</summary>
    public IBrush OnAccent => IsDark ? new ImmutableSolidColorBrush(Color.Parse("#1D0E11")) : Paper;
    // Layers, so nothing that can be pressed is as black as the window: screens, buttons, and the button under the outline.
    /// <summary>Behind a screen that opens over the window.</summary>
    public IBrush Panel => IsDark ? new ImmutableSolidColorBrush(Mix(0.07)) : Paper;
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

    private bool IsDark => Variant == ThemeVariant.Dark;

    /// <summary>An opaque shade between the background (0) and the foreground (1), slightly warmed by the accent.</summary>
    public Color Mix(double amount) => Lerp(Lerp(Background, Foreground, amount), Highlight, amount > 0 ? 0.03 : 0);

    public static Theme Find(string? name) => All.FirstOrDefault(t => t.Name == name) ?? All[0];

    private static Color Lerp(Color from, Color to, double part)
    {
        return Color.FromRgb(Blend(from.R, to.R), Blend(from.G, to.G), Blend(from.B, to.B));

        byte Blend(byte a, byte b) => (byte)Math.Round(double.Lerp(a, b, part));
    }
}
