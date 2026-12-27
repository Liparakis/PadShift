using System.Reflection;

namespace PadShift.Core.Languages;

/// <summary>Every text that people read, by its key, in the language in use. The English ones are in <c>english.json</c>.</summary>
/// <remarks>
///     Deliberately static, like <see cref="System.Globalization.CultureInfo.CurrentUICulture" />: a process has one
///     language, and nothing but
///     what is shown depends on it. Safe from any thread, since a language never changes and is replaced as a whole.
///     Texts must be asked for when they are shown, never kept in a static field.
/// </remarks>
public static class Texts {
    public const string EnglishId = "english";
    private const string Folder = "languages.";

    public static Language English { get; } = Language.Read(EnglishId, ReadBuiltIn(EnglishId), null);

    // Below English, since static fields are set in this order.
    private static volatile Language _current = English;

    public static Language Current => _current;

    /// <summary>The names of the languages that come with PadShift, without English.</summary>
    public static IEnumerable<string> BuiltIn => typeof(Texts).Assembly.GetManifestResourceNames()
                                                              .Where(n => n.StartsWith(Folder, StringComparison.Ordinal)
                                                              ).Select(n => n[Folder.Length..^".json".Length])
                                                              .Where(n => n != EnglishId).Order(StringComparer.Ordinal);

    public static void Use(Language language) {
        _current = language;
    }

    /// <summary>The text with this key. English fills in for what the language does not have.</summary>
    public static string Of(string key) {
        return _current.Find(key) ?? English.Find(key) ?? key;
    }

    /// <summary>The text with this key, with its numbered gaps filled.</summary>
    public static string Of(string key, params ReadOnlySpan<object?> values) {
        return Language.Fill(Of(key), values);
    }

    public static string ReadBuiltIn(string id) {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(Folder + id + ".json") ??
                           throw new InvalidOperationException($"The language {id} is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
