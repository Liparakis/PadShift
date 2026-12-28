using System.Text;

namespace PadShift.Lab.Studio;

/// <summary>
///     A text with values in it that change, such as <c>It is {time}</c>. A name that is not known stays as it was
///     written, so a mistake can be seen.
/// </summary>
internal sealed class LiveText {
    /// <summary>In front of the ID of a script. Its output takes the place of the name.</summary>
    public const string Script = "script:";

    /// <summary>What can stand between the braces, besides a script.</summary>
    public static IReadOnlyList<string> Names { get; } = ["time", "date", "battery", "controller", "profile"];

    private readonly List<(string Text, bool IsName)> _parts = [];

    public LiveText(string text) {
        for (var at = 0; at < text.Length;) {
            var open = text.IndexOf('{', at);
            var close = open < 0 ? -1 : text.IndexOf('}', open);
            var name = close < 0 ? "" : text[(open + 1)..close];
            if (!Names.Contains(name) && !name.StartsWith(Script, StringComparison.Ordinal)) {
                var end = open < 0 ? text.Length : open + 1;
                _parts.Add((text[at..end], false));
                at = end;
                continue;
            }

            if (open > at) _parts.Add((text[at..open], false));
            _parts.Add((name, true));
            at = close + 1;
        }
    }

    public bool IsLive => _parts.Any(p => p.IsName);

    /// <summary>The IDs of the scripts in it.</summary>
    public IEnumerable<string> Scripts =>
        _parts.Where(p =>
            p.IsName && p.Text.StartsWith(Script, StringComparison.Ordinal)).Select(p => p.Text[Script.Length..]);

    /// <summary>The same text as it is written, without the scripts.</summary>
    public string WithoutScripts() {
        return string.Concat(
            _parts.Select(
                p => !p.IsName ? p.Text : p.Text.StartsWith(Script, StringComparison.Ordinal) ? "" : $"{{{p.Text}}}"
            )
        );
    }

    public string Fill(Func<string, string> valueOf) {
        var filled = new StringBuilder();
        foreach (var (text, isName) in _parts) filled.Append(isName ? valueOf(text) : text);
        return filled.ToString();
    }
}
