using Avalonia.Media;

namespace PadShift.Lab.Shell;

/// <summary>The accent the user picks, as a hue. Its lightness is adjusted, so it stays readable whatever the hue.</summary>
internal static class AccentColor {
    /// <summary>No hue: white in the dark theme and black in the light one.</summary>
    public const int Neutral = -1;

    public const int Default = 215;
    public const int Hues = 360;
    private const double DarkContrast = 7, LightContrast = 4.6;

    public static bool IsValid(int accent) {
        return accent is >= Neutral and < Hues;
    }

    /// <param name="isDark">Whether it is shown on dark surfaces.</param>
    /// <param name="surface">The surface, when it is not black or white.</param>
    public static Color Of(int accent, bool isDark, Color? surface = null) {
        if (accent == Neutral) return isDark ? Color.FromRgb(250, 250, 250) : Color.FromRgb(16, 16, 20);
        var ground = surface ?? (isDark ? Colors.Black : Colors.White);
        for (var step = 0;; step++) {
            var lightness = isDark ? 0.6 + step * 0.01 : 0.5 - step * 0.01;
            var color = new HslColor(1, accent, 0.92, lightness).ToRgb();
            if (lightness is <= 0 or >= 1 || Contrast(color, ground) >= (isDark ? DarkContrast : LightContrast))
                return color;
        }
    }

    /// <summary>From 1 to 21, as WCAG 2 defines it.</summary>
    public static double Contrast(Color a, Color b) {
        var (first, second) = (Luminance(a), Luminance(b));
        return (Math.Max(first, second) + 0.05) / (Math.Min(first, second) + 0.05);
    }

    private static double Luminance(Color color) {
        return 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);

        static double Linear(byte value) {
            return value / 255.0 is var part && part <= 0.04045
                ? part / 12.92
                : Math.Pow((part + 0.055) / 1.055, 2.4);
        }
    }
}
