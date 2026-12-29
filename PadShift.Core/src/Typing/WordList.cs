namespace PadShift.Core.Typing;

/// <summary>
///     Finishes common English and Greek words, and before those the user's own ones. Nothing the user types is added
///     or kept.
/// </summary>
/// <remarks>Safe from any thread.</remarks>
public sealed class WordList {
    internal const int Most = 3;

    /// <summary>As many own words as are used. All are looked through for each letter typed.</summary>
    public const int MostOwn = 20_000;

    internal const int LongestWord = 32;

    // One letter fits nearly everything, so guessing would only distract.
    private const int ShortestStart = 2;

    // PadShift runs without the language data of .NET, which could do this.
    private const string Accented = "άέήίόύώϊϋΐΰ", Unaccented = "αεηιουωιυιυ";

    // Each language is ordered roughly by how common its words are, which is how they are suggested. Their letters
    // differ, so a start only fits one of them.
    private static readonly (string Word, string Plain)[] Words =
        [.. Load("words.txt").Concat(Load("words-greek.txt")).Select(w => (w, Plain(w)))];

    private volatile (string Word, string Plain)[] _own = [];

    /// <summary>How many words of the user are suggested.</summary>
    public int OwnCount => _own.Length;

    /// <summary>Suggests these before all others, the first ones first, instead of the earlier own words.</summary>
    /// <param name="lines">
    ///     One word at the start of each. What follows it is ignored, such as how common it is. So are lines that start
    ///     with something other than a letter, and words the keyboard could not finish.
    /// </param>
    public void UseOwn(IEnumerable<string> lines) {
        _own = [
            .. lines.SelectMany(l => l.Split((char[]?) null, 2, StringSplitOptions.RemoveEmptyEntries).Take(1))
                    .Where(IsWord).Distinct().Take(MostOwn).Select(w => (w, Plain(w)))
        ];
    }

    // It is typed into other apps, so it can hold nothing but a word.
    private static bool IsWord(string text) {
        return text.Length is > ShortestStart and <= LongestWord && char.IsLetter(text[0]) &&
               text.All(c => char.IsLetter(c) || c is '\'' or '’' or '-');
    }

    /// <summary>Accents and case do not matter, since many people leave them out.</summary>
    internal string[] Complete(string start) {
        if (start.Length < ShortestStart) return [];
        var plain = Plain(start);
        return [
            .. _own.Concat(Words)
                   .Where(w => w.Plain.Length > plain.Length && w.Plain.StartsWith(plain, StringComparison.Ordinal))
                   .Select(w => w.Word).Distinct().Take(Most)
        ];
    }

    /// <summary>The Greek letter with an accent, or null when it cannot have one.</summary>
    internal static char? WithAccent(char letter) {
        var place = Unaccented.IndexOf(char.ToLowerInvariant(letter), StringComparison.Ordinal);
        return place < 0 ? null : char.IsUpper(letter) ? char.ToUpperInvariant(Accented[place]) : Accented[place];
    }

    // As long as the word itself, so places in both match.
    private static string Plain(string word) {
        return string.Concat(
            word.Select(c =>
                char.ToLowerInvariant(c) is var lower &&
                Accented.IndexOf(lower, StringComparison.Ordinal) is >= 0 and var place
                    ? Unaccented[place]
                    : lower
            )
        );
    }

    private static IEnumerable<string> Load(string name) {
        using var stream = typeof(WordList).Assembly.GetManifestResourceStream(name) ??
                           throw new InvalidOperationException($"{name} is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split((char[]?) null, StringSplitOptions.RemoveEmptyEntries).Distinct();
    }
}
