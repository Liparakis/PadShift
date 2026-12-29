using System.Diagnostics.CodeAnalysis;
using Avalonia.Media;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Studio;

/// <summary>
///     The colors of a design. A name follows the skin in use, such as <c>accent</c>. Anything else is one fixed color
///     as
///     <c>#RRGGBB</c>, or <c>#AARRGGBB</c> to see through it.
/// </summary>
internal static class Paint {
    public const string Ink = "ink";
    public const string None = "none";
    public const string Accent = "accent";

    /// <summary>The names, from what is used most.</summary>
    public static IReadOnlyList<string> Names { get; } = [Ink, "quiet", Accent, "on-accent", "raised", "paper", None];

    /// <summary>The colors that a design has of its own, see <see cref="Design.Colors" />.</summary>
    public static IReadOnlyList<string> Own { get; } = ["color-1", "color-2", "color-3", "color-4"];

    public static bool IsValid([NotNullWhen(true)] string? color) {
        return color is not null && (Names.Contains(color) || Own.Contains(color) ||
                                     (
                                         color.Length is 7 or 9 && color[0] == '#' &&
                                             color.Skip(1).All(char.IsAsciiHexDigit)
                                     ));
    }

    public static Color Of(string color, Theme theme) {
        return color switch {
            Ink => theme.Foreground,
            "quiet" => Color.FromArgb(
                (byte) (255 * Theme.Quiet), theme.Foreground.R, theme.Foreground.G, theme.Foreground.B
            ),
            Accent => theme.Highlight,
            "on-accent" => theme.IsDark ? Color.FromRgb(16, 16, 20) : theme.Background,
            "raised" => theme.Mix(theme.IsDark ? 0.145 : 0.06),
            "paper" => theme.Background,
            None => Colors.Transparent,
            _ => Color.Parse(color)
        };
    }

    /// <summary>A strong color with this hue, or white for none.</summary>
    public static string OfHue(int hue) {
        var color = AccentColor.Of(hue, true);
        return $"#{color.R:X2}{color.G:X2}{color.B:X2}";
    }

    /// <summary>The hue of a fixed color, or <see cref="AccentColor.Neutral" /> for a gray and for a name.</summary>
    public static int HueOf(string color) {
        if (color[0] != '#') return AccentColor.Neutral;
        var hsl = Color.Parse(color).ToHsl();
        return hsl.S < 0.05 ? AccentColor.Neutral : (int) Math.Round(hsl.H) % AccentColor.Hues;
    }
}
