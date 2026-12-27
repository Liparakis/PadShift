namespace PadShift.Core.Typing;

/// <summary>Finishes common English and Greek words. Nothing the user types is added or kept.</summary>
internal static class WordList {
    public const int Most = 3;

    // One letter fits nearly everything, so guessing would only distract.
    private const int ShortestStart = 2;

    // PadShift runs without the language data of .NET, which could do this.
    private const string Accented = "άέήίόύώϊϋΐΰ", Unaccented = "αεηιουωιυιυ";

    // Each language is ordered roughly by how common its words are, which is how they are suggested. Their letters
    // differ, so a start only fits one of them.
    private static readonly (string Word, string Plain)[] Words =
        [.. Load("words.txt").Concat(Load("words-greek.txt")).Select(w => (w, Plain(w)))];

    /// <summary>Accents and case do not matter, since many people leave them out.</summary>
    public static string[] Complete(string start) {
        if (start.Length < ShortestStart) return [];
        var plain = Plain(start);
        return [
            .. Words.Where(w => w.Plain.Length > plain.Length && w.Plain.StartsWith(plain, StringComparison.Ordinal))
                    .Take(Most).Select(w => w.Word)
        ];
    }

    /// <summary>The Greek letter with an accent, or null when it cannot have one.</summary>
    public static char? WithAccent(char letter) {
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
