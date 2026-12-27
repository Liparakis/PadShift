namespace PadShift.Platform.Windows.Desktop;

/// <summary>Turns saved key combinations, such as <c>ctrl+shift+s</c>, into Windows key codes.</summary>
/// <remarks>
///     Codes: https://learn.microsoft.com/windows/win32/inputdev/virtual-key-codes. The names are saved, so they must
///     never change.
/// </remarks>
public static class KeyNames {
    private const int MostKeys = 5;

    private static readonly Dictionary<string, ushort> Codes = new() {
        ["ctrl"] = 0x11, ["alt"] = 0x12, ["shift"] = 0x10, ["win"] = 0x5B,
        ["backspace"] = 0x08, ["tab"] = 0x09, ["enter"] = 0x0D, ["escape"] = 0x1B, ["space"] = 0x20,
        ["page_up"] = 0x21, ["page_down"] = 0x22, ["end"] = 0x23, ["home"] = 0x24, ["left"] = 0x25, ["up"] = 0x26,
        ["right"] = 0x27, ["down"] = 0x28,
        ["print_screen"] = 0x2C, ["insert"] = 0x2D, ["delete"] = 0x2E,
        ["plus"] = 0xBB, ["comma"] = 0xBC, ["minus"] = 0xBD, ["period"] = 0xBE,
        ["mute"] = 0xAD, ["volume_down"] = 0xAE, ["volume_up"] = 0xAF, ["next_track"] = 0xB0, ["previous_track"] = 0xB1,
        ["stop_media"] = 0xB2, ["play_pause"] = 0xB3
    };

    /// <summary>The keys in the order to press them, or null when the text is not a combination.</summary>
    public static ushort[]? Parse(string combination) {
        var names = combination.Split('+');
        if (names.Length > MostKeys) return null;
        var codes = Array.ConvertAll(names, CodeOf);
        return codes.Contains((ushort) 0) || codes.Distinct().Count() != codes.Length ? null : codes;
    }

    private static ushort CodeOf(string name) {
        // Letters and digits have the code of their capital.
        if (name.Length == 1 && (char.IsAsciiLetterLower(name[0]) || char.IsAsciiDigit(name[0])))
            return char.ToUpperInvariant(name[0]);
        if (name.Length is 2 or 3 && name[0] == 'f' && int.TryParse(name.AsSpan(1), out var number) &&
            number is >= 1 and <= 24) return (ushort) (0x6F + number);
        return Codes.GetValueOrDefault(name);
    }
}
