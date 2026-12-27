namespace PadShift.Voice.Commands;

/// <summary>What can be said for the actions PadShift comes with, in English. The IDs mean nothing here.</summary>
public static class SpokenPhrases {
    public static IReadOnlyList<(string Phrase, string Id)> All { get; } = Read();

    private static List<(string, string)> Read() {
        using var reader = new StreamReader(typeof(SpokenPhrases).Assembly.GetManifestResourceStream("phrases.txt")!);
        var all = new List<(string, string)>();
        while (reader.ReadLine() is { } line) {
            if (line.StartsWith('#') || line.Split('=', StringSplitOptions.TrimEntries) is not
                    [var id, var phrases]) continue;
            all.AddRange(phrases.Split('|', StringSplitOptions.TrimEntries).Select(phrase => (phrase, id)));
        }

        return all;
    }
}
