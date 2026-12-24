namespace PadShift.Core.Typing;

/// <summary>Finishes common English words. Nothing the user types is added or kept.</summary>
internal static class WordList
{
    public const int Most = 3;
    // One letter fits nearly everything, so guessing would only distract.
    private const int ShortestStart = 2;

    // Roughly by how common they are. That is also the order in which they are suggested.
    private static readonly string[] Words = Load();

    public static string[] Complete(string start) => start.Length < ShortestStart ? [] :
        [.. Words.Where(w => w.Length > start.Length && w.StartsWith(start, StringComparison.OrdinalIgnoreCase)).Take(Most)];

    private static string[] Load()
    {
        using var stream = typeof(WordList).Assembly.GetManifestResourceStream("words.txt") ?? throw new InvalidOperationException("The word list is missing.");
        using var reader = new StreamReader(stream);
        return [.. reader.ReadToEnd().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Distinct()];
    }
}
