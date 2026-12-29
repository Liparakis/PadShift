namespace PadShift.Lab.Shell;

/// <summary>What lies behind PadShift's window. The names are saved in skins.</summary>
internal enum Backdrop {
    None,
    Wallpaper,
    Picture
}

/// <summary>Everything a skin decides. Only data, so a skin can never run anything.</summary>
/// <param name="Id">Saved, so it must never change.</param>
/// <param name="Accent">See <see cref="AccentColor" />.</param>
/// <param name="Tint">The hue of the background, or <see cref="AccentColor.Neutral" /> for black or white.</param>
/// <param name="Glass">How much of the backdrop shows through, from 0 to 100. Text stays readable at all of
/// them.</param>
/// <param name="IsSoft">Whether the picture is blurred. The wallpaper always is.</param>
/// <param name="Roundness">In percent. 0 makes every corner sharp.</param>
internal sealed record SkinDefinition(
    string Id,
    string Name,
    bool IsDark,
    int Accent,
    int Tint = AccentColor.Neutral,
    Backdrop Backdrop = Backdrop.Wallpaper,
    int Glass = SkinDefinition.UsualGlass,
    bool IsSoft = false,
    int Roundness = 100
) {
    public const string OwnPrefix = "user:skin/";
    public const int UsualGlass = 95;

    /// <summary>Whether the user made it.</summary>
    public bool IsOwn => Id.StartsWith(OwnPrefix, StringComparison.Ordinal);

    /// <summary>The file with its picture, if it has one. Not saved, since it always lies beside the skin.</summary>
    public string? Picture { get; init; }

    public bool IsValid => AccentColor.IsValid(Accent) && AccentColor.IsValid(Tint) && Glass is >= 0 and <= 100 &&
                           Roundness is >= 0 and <= 100;

    /// <summary>One of the three that come with PadShift: Glass, Void, and Light. Only a dark one can be
    /// glass.</summary>
    public static SkinDefinition BuiltIn(bool isDark, int accent, bool isGlass) {
        var name = !isDark ? "light" : isGlass ? "glass" : "void";
        return new SkinDefinition(
            "padshift:skin/" + name, Texts.Of("theme." + name), isDark, accent,
            Backdrop: isDark && isGlass ? Backdrop.Wallpaper : Backdrop.None
        );
    }
}
