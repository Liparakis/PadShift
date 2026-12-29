using System.Text;

namespace PadShift.Voice.Commands;

/// <summary>Finds what a spoken phrase stands for. What was said only ever chooses from this list and is never
/// run.</summary>
/// <remarks>
///     Only a whole phrase counts, so "don't close this window" does not close it. A phrase that stands for two things
///     stands for
///     neither, since guessing could do harm. Immutable, so safe from any thread.
/// </remarks>
public sealed class PhraseBook {
    // Null for a phrase that stands for more than one thing.
    private readonly Dictionary<string, string?> _ids = [];

    /// <param name="phrases">What can be said, and the ID it stands for.</param>
    public PhraseBook(IEnumerable<(string Phrase, string Id)> phrases) {
        foreach (var (phrase, id) in phrases) {
            var key = Simplify(phrase);
            if (key.Length == 0) continue;
            _ids[key] = _ids.TryGetValue(key, out var other) && other != id ? null : id;
        }
    }

    /// <summary>The ID, or null when nothing or more than one thing fits.</summary>
    public string? Find(string spoken) {
        return _ids.GetValueOrDefault(Simplify(spoken));
    }

    /// <summary>What counts of a phrase: lower case letters and digits with single spaces.</summary>
    public static string Simplify(string text) {
        var simple = new StringBuilder(text.Length);
        foreach (var c in text) {
            if (c is '\'' or '’') continue;
            if (char.IsLetterOrDigit(c)) simple.Append(char.ToLowerInvariant(c));
            else if (simple.Length > 0 && simple[^1] != ' ') simple.Append(' ');
        }

        return simple.ToString().TrimEnd();
    }
}
