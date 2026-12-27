namespace PadShift.Lab.Dialogs;

/// <summary>The strengths of vibration to choose from.</summary>
internal static class Vibration {
    public static (string Name, double Strength)[] Levels => [
        (Texts.Of("common.off"), 0), (Texts.Of("vibration.light"), 0.2), (Texts.Of("common.medium"), 0.35),
        (Texts.Of("common.strong"), 0.8)
    ];

    /// <summary>The level closest to a strength, since the lab tools can set anything between.</summary>
    public static int Nearest(double strength) {
        return Enumerable.Range(0, Levels.Length).MinBy(i => Math.Abs(Levels[i].Strength - strength));
    }
}
