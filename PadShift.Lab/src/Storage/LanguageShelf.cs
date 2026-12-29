using PadShift.Core.Typing;

namespace PadShift.Lab.Storage;

/// <summary>
///     The languages to choose from: those that come with PadShift, and files the user put into the languages folder.
///     UI thread only.
/// </summary>
/// <remarks>A file with the name of one that comes with PadShift takes its place, so a translator can try a change.</remarks>
internal sealed class LanguageShelf {
    private const string WordsFile = "words.txt";
    private const int LargestWordsFile = 1 << 20;

    private const string EmptyWords = """
                                      # The keyboard suggests the words in this file first. One word on each line, the
                                      # most useful ones first. Lists with a number after each word work too.

                                      """;

    private const int MostFiles = 100;
    private readonly LabFolder _folder;
    private readonly string _own;

    public LanguageShelf(LabFolder folder) {
        _folder = folder;
        _own = Path.Combine(folder.Root, "languages");
        Reload();
        var id = folder.LoadLanguage(Problems) ?? Texts.EnglishId;
        if (All.FirstOrDefault(l => l.Id == id) is { } used) Texts.Use(used);
        else Problems.Add($"The language {id} is missing, so PadShift is in English.");
    }

    /// <summary>English first, then by name.</summary>
    public IReadOnlyList<Language> All { get; private set; } = [];

    /// <summary>What the keyboard suggests, with the user's own words from the same folder.</summary>
    public WordList Words { get; } = new();

    /// <summary>What could not be used, and why.</summary>
    public List<string> Problems { get; } = [];

    /// <summary>Reads the files again, and shows the language in use as it is now.</summary>
    public void Reload() {
        Problems.Clear();
        var found = Texts.BuiltIn.ToDictionary(id => id, id => Language.Read(id, Texts.ReadBuiltIn(id), Texts.English));
        foreach (var path in Files()) {
            var id = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            if (id == Texts.EnglishId) continue;
            try {
                if (new FileInfo(path).Length > Language.LargestFile)
                    throw new FormatException("The file is too large.");
                found[id] = Language.Read(id, File.ReadAllText(path), Texts.English);
            } catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException) {
                Problems.Add($"languages\\{Path.GetFileName(path)} was not used: {e.Message}");
            }
        }

        All = [
            Texts.English,
            .. found.Values.OrderBy(l => l.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ThenBy(l => l.Id, StringComparer.Ordinal)
        ];
        if (All.FirstOrDefault(l => l.Id == Texts.Current.Id) is { } used) Texts.Use(used);
        ReloadWords();
    }

    private void ReloadWords() {
        var path = Path.Combine(_own, WordsFile);
        try {
            if (File.Exists(path) && new FileInfo(path).Length > LargestWordsFile)
                throw new FormatException("The file is too large.");
            Words.UseOwn(File.Exists(path) ? File.ReadLines(path) : []);
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException) {
            Problems.Add($"languages\\{WordsFile} was not used: {e.Message}");
        }
    }

    public void Use(Language language) {
        Texts.Use(language);
        try {
            _folder.SaveLanguage(language.Id);
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            Problems.Add($"The language was not saved: {e.Message}");
        }
    }

    /// <summary>Puts the English file next to the user's own ones, to translate from, and a file for words.</summary>
    /// <returns>The folder.</returns>
    /// <exception cref="IOException">It could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">It could not be written.</exception>
    public string PrepareTranslation() {
        Directory.CreateDirectory(_own);
        LabFolder.WriteSafely(Path.Combine(_own, Texts.EnglishId + ".json"), Texts.ReadBuiltIn(Texts.EnglishId));
        var words = Path.Combine(_own, WordsFile);
        if (!File.Exists(words)) LabFolder.WriteSafely(words, EmptyWords);
        return _own;
    }

    private IEnumerable<string> Files() {
        try {
            return Directory.Exists(_own)
                ? [.. Directory.EnumerateFiles(_own, "*.json").Order(StringComparer.OrdinalIgnoreCase).Take(MostFiles)]
                : [];
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            Problems.Add($"The languages folder could not be read: {e.Message}");
            return [];
        }
    }
}
