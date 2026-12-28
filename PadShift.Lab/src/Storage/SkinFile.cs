using System.Text.Json;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Storage;

/// <summary>A skin as it is written, in a file of its own or in one that is shared.</summary>
/// <remarks>See <see cref="SkinDefinition" /> for what the values mean.</remarks>
internal sealed record SkinFile(
    int Version,
    string? Name,
    string? Look,
    int Accent,
    int Tint,
    string? Backdrop,
    int Glass,
    bool Soft,
    int Roundness
) {
    private const int Current = 1;

    public static SkinFile Of(SkinDefinition skin) {
        return new SkinFile(
            Current, skin.Name, skin.IsDark ? "dark" : "light", skin.Accent, skin.Tint,
            skin.Backdrop.ToString().ToLowerInvariant(), skin.Glass, skin.IsSoft, skin.Roundness
        );
    }

    /// <exception cref="JsonException">It is from a newer version, or a value is not allowed.</exception>
    public SkinDefinition ToSkin(string id) {
        if (Version != Current) throw new JsonException("It is from a newer PadShift, or no skin.");
        var backdrop = Enum.GetValues<Shell.Backdrop>().Where(b => b.ToString().ToLowerInvariant() == Backdrop).ToArray();
        if (Name is null || !OwnButton.IsName(Name) || Look is not ("dark" or "light") || backdrop.Length == 0)
            throw new JsonException("It has a value that PadShift does not know.");
        var skin = new SkinDefinition(id, Name, Look == "dark", Accent, Tint, backdrop[0], Glass, Soft, Roundness);
        return skin.IsValid ? skin : throw new JsonException("It has a value that is out of range.");
    }
}
