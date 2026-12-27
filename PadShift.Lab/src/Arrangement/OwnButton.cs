using PadShift.Lab.Shell;

namespace PadShift.Lab.Arrangement;

internal enum ButtonShape {
    /// <summary>The icon beside the name.</summary>
    Pill,

    /// <summary>The icon above the name.</summary>
    Tile,

    /// <summary>Only the icon and the name, without a background.</summary>
    Word
}

/// <summary>A button that the user made for the front page. It only names an action, and holds nothing that runs.</summary>
/// <param name="Id">Also the ID of its block, so every page keeps its own place for it.</param>
/// <param name="Action">The ID of what it does. One that is not known here is kept, and only says so when it is pressed.</param>
/// <param name="Name">Null to be called like its action.</param>
/// <param name="Color">A hue, or <see cref="AccentColor.Neutral" /> for none.</param>
internal sealed record OwnButton(
    string Id,
    string Action,
    string? Name = null,
    int Color = AccentColor.Neutral,
    ButtonShape Shape = ButtonShape.Pill
) {
    public const string Prefix = "user:button/";
    public const int Most = 60;
    private const int LongestAction = 64;

    public static string NewId() {
        return Prefix + Guid.NewGuid().ToString("N")[..12];
    }

    /// <summary>Whether it can be used as it was read from a file.</summary>
    public bool IsValid() {
        return Id?.StartsWith(Prefix, StringComparison.Ordinal) == true && Id.Length <= LongestAction &&
               Action is { Length: > 0 and <= LongestAction } && (Name is null || IsName(Name)) &&
               AccentColor.IsValid(Color) && Enum.IsDefined(Shape);
    }

    private static bool IsName(string name) {
        return name.Length is > 0 and <= Actions.UserActions.LongestName && !name.Any(char.IsControl);
    }
}
