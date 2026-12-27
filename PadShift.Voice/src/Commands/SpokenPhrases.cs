namespace PadShift.Voice.Commands;

/// <summary>What can be said in a language for the actions PadShift comes with. The IDs mean nothing here.</summary>
public static class SpokenPhrases
{
    /// <param name="language">Two letters. A language without a list has no phrases.</param>
    public static IReadOnlyList<(string Phrase, string Id)> Of(string language)
    {
        using var stream = typeof(SpokenPhrases).Assembly.GetManifestResourceStream($"phrases.{language}.txt");
        if (stream is null) return [];
        using var reader = new StreamReader(stream);
        var all = new List<(string, string)>();
        while (reader.ReadLine() is { } line)
        {
            if (line.StartsWith('#') || line.Split('=', StringSplitOptions.TrimEntries) is not [var id, var phrases]) continue;
            all.AddRange(phrases.Split('|', StringSplitOptions.TrimEntries).Select(phrase => (phrase, id)));
        }

        return all;
    }
}
