namespace PadShift.Lab.Dialogs;

/// <summary>The strengths of vibration to choose from.</summary>
internal static class Vibration
{
    public static readonly (string Name, double Strength)[] Levels = [("Off", 0), ("Light", 0.2), ("Medium", 0.35), ("Strong", 0.8)];

    /// <summary>The level closest to a strength, since the lab tools can set anything between.</summary>
    public static int Nearest(double strength) => Enumerable.Range(0, Levels.Length).MinBy(i => Math.Abs(Levels[i].Strength - strength));
}
