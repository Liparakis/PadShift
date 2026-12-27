using System.Collections.Frozen;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PadShift.Core.Languages;

/// <summary>
///     Every text of PadShift in one language. Read from a file that anyone can write, so it is checked and holds
///     only text.
/// </summary>
/// <remarks>Immutable, so any thread can read it.</remarks>
public sealed partial class Language {
    public const int LargestFile = 512 * 1024;
    private const int Format = 1;
    private const int LongestText = 600;
    private const int LongestName = 40;

    private static readonly JsonSerializerOptions Readable = new(JsonSerializerDefaults.Web)
        { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private readonly FrozenDictionary<string, string> _texts;

    private Language(string id, string name, Dictionary<string, string> texts, int left) {
        (Id, Name, _texts, Left) = (id, name, texts.ToFrozenDictionary(StringComparer.Ordinal), left);
    }

    /// <summary>The name of its file, which is what gets saved.</summary>
    public string Id { get; }

    /// <summary>What its speakers call it.</summary>
    public string Name { get; }

    /// <summary>How many texts are missing or cannot be used. Those stay English.</summary>
    public int Left { get; }

    public IEnumerable<string> Keys => _texts.Keys;

    public string? Find(string key) {
        return _texts.GetValueOrDefault(key);
    }

    /// <param name="english">Has every text. Null only while reading English itself.</param>
    /// <exception cref="FormatException">The file as a whole cannot be used.</exception>
    public static Language Read(string id, string json, Language? english) {
        LanguageFile? file;
        try {
            file = JsonSerializer.Deserialize<LanguageFile>(json, Readable);
        } catch (JsonException e) {
            throw new FormatException($"Line {e.LineNumber + 1} is not written correctly.", e);
        }

        if (file is not { Format: Format, Texts: { } texts }) throw new FormatException("The format is unknown.");
        if (file.Language is not { } name || string.IsNullOrWhiteSpace(name) || name.Length > LongestName ||
            name.Any(char.IsControl)) throw new FormatException("The language has no valid name.");
        var usable = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, text) in texts) {
            if (text is null || !IsUsable(text)) continue;
            // A gap that English does not have would never be filled, and a missing one would hide something.
            if (english is null || (english.Find(key) is { } original && Gaps(original).SetEquals(Gaps(text))))
                usable[key] = text;
        }

        return new Language(id, name.Trim(), usable, (english?._texts.Count ?? texts.Count) - usable.Count);
    }

    /// <summary>
    ///     Fills the numbered gaps. Not <see cref="string.Format(string, object?[])" />, since a file could ask that for
    ///     a huge padding.
    /// </summary>
    public static string Fill(string text, params ReadOnlySpan<object?> values) {
        // One pass, so a value that looks like a gap stays as it is.
        var filled = new StringBuilder(text.Length + 16);
        for (var i = 0; i < text.Length; i++) {
            if (text[i] == '{' && i + 2 < text.Length && text[i + 2] == '}' && text[i + 1] - '0' is >= 0 and var gap &&
                gap < values.Length) {
                filled.Append(Convert.ToString(values[gap], CultureInfo.InvariantCulture));
                i += 2;
            } else filled.Append(text[i]);
        }

        return filled.ToString();
    }

    private static bool IsUsable(string text) {
        return text.Length is > 0 and <= LongestText &&
               !string.IsNullOrWhiteSpace(text) && !text.Any(char.IsControl);
    }

    private static HashSet<string> Gaps(string text) {
        return [.. Gap().Matches(text).Select(m => m.Value)];
    }

    [GeneratedRegex(@"\{\d\}")]
    private static partial Regex Gap();

    private sealed record LanguageFile(int Format, string? Language, Dictionary<string, string?>? Texts);
}
