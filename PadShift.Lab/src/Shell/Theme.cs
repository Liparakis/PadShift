using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Styling;

namespace PadShift.Lab.Shell;

/// <summary>Colors of PadShift's own window. The name is saved, so it must not change.</summary>
/// <param name="Variant">The matching look for the window buttons and scroll bars.</param>
internal sealed record Theme(string Name, Color Background, Color Foreground, ThemeVariant Variant)
{
    /// <summary>Quieter text. An opacity instead of a color, so it also fits an inverted button.</summary>
    public const double Quiet = 0.74;

    private static readonly Color Bright = Color.Parse("#FAFAFA");
    private static readonly Color Dark = Color.Parse("#101014");

    public static IReadOnlyList<Theme> All { get; } =
    [
        new("Void", Color.Parse("#000000"), Bright, ThemeVariant.Dark),
        new("Light", Color.Parse("#FFFFFF"), Dark, ThemeVariant.Light),
    ];

    public IBrush Paper { get; } = new ImmutableSolidColorBrush(Background);
    public IBrush Ink { get; } = new ImmutableSolidColorBrush(Foreground);
    public IBrush Line { get; } = new ImmutableSolidColorBrush(Foreground, 0.2);
    public IBrush Edge { get; } = new ImmutableSolidColorBrush(Foreground, 0.6);

    /// <summary>An opaque shade between the background (0) and the foreground (1).</summary>
    public Color Mix(double amount)
    {
        return Color.FromRgb(Blend(Background.R, Foreground.R), Blend(Background.G, Foreground.G), Blend(Background.B, Foreground.B));

        byte Blend(byte from, byte to) => (byte)Math.Round(double.Lerp(from, to, amount));
    }

    public static Theme Find(string? name) => All.FirstOrDefault(t => t.Name == name) ?? All[0];
}
