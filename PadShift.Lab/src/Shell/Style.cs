namespace PadShift.Lab.Shell;

/// <summary>The shapes, the font, and the light of PadShift's own window. Colors are in <see cref="Theme" />.</summary>
/// <param name="Font">The first of these that the computer has.</param>
/// <param name="Card">How round a block is.</param>
/// <param name="Row">How round a row in a list is.</param>
/// <param name="Setting">How round a row of settings is.</param>
/// <param name="Pill">How round every other button is. More than half its height makes it a pill.</param>
/// <param name="IsLit">Whether dark controllers are nearly black with a bright edge, on a plain background.</param>
internal sealed record Style(
    string Font,
    double Card,
    double Row,
    double Setting,
    double Pill,
    bool IsLit = false
) {
    public static Style Classic { get; } = new("Bahnschrift, Segoe UI", 26, 12, 16, 100);

    public static Style Stage { get; } = Classic with { Font = "Segoe UI Variable Display, Segoe UI", IsLit = true };

    /// <param name="part">1 for as round as it is, and 0 for sharp corners.</param>
    public Style Rounded(double part) {
        // A pill has as much as fits, so the first step below that starts at half the height of a button.
        const double half = 20;
        return part >= 1
            ? this
            : this with { Card = Card * part, Row = Row * part, Setting = Setting * part, Pill = half * part };
    }
}
