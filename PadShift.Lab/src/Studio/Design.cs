using Avalonia;
using PadShift.Lab.Arrangement;

namespace PadShift.Lab.Studio;

/// <summary>Something the user drew: a block for any page, or a whole page.</summary>
/// <param name="Id">Also the ID of its block or page, so it must never change.</param>
/// <param name="Folder">Where its pictures and fonts are.</param>
/// <param name="Elements">From the back to the front.</param>
internal sealed record Design(
    string Id,
    string Name,
    double Width,
    double Height,
    IReadOnlyList<Element> Elements,
    string Folder
) {
    public const string Prefix = "user:design/";
    public const int Most = 60;
    public const int MostElements = 200;

    public Size Size => new(Width, Height);

    /// <summary>Whether it is what lies on an empty page, and no block to add to others.</summary>
    public bool IsPage { get; init; }

    /// <summary>The controller on a page whose buttons can be selected, if it has one.</summary>
    public Element? UsedPad => IsPage
        ? Elements.FirstOrDefault(e => e is { Kind: ElementKind.Controller, IsUsed: true })
        : null;

    /// <summary>Whether everything in it can be used as it was read from a file.</summary>
    public bool IsValid() {
        return Name is { } name && OwnButton.IsName(name) && Width is >= 20 and <= 1280 && Height is >= 20 and <= 720 &&
               Elements is { Count: <= MostElements } && Elements.All(e => e?.IsValid() == true) &&
               Elements.DistinctBy(e => e.Id).Count() == Elements.Count;
    }

    /// <summary>Only a plain name, so it can never lead out of the folder of its design.</summary>
    public static bool IsFileName(string name) {
        return name.Length is > 0 and <= 100 && name[0] != '.' && name[^1] is not ('.' or ' ') &&
               name.All(c => char.IsLetterOrDigit(c) || c is '-' or '_' or '.' or ' ' or '(' or ')') &&
               !IsDevice(name);

        // Windows takes these for devices, whatever comes after the dot.
        static bool IsDevice(string name) {
            var stem = name.Split('.')[0].TrimEnd().ToUpperInvariant();
            return stem is "CON" or "PRN" or "AUX" or "NUL" ||
                   (stem.Length == 4 && stem[..3] is "COM" or "LPT" && char.IsDigit(stem[3]));
        }
    }

    /// <summary>The path of a file beside it, or null when there is none.</summary>
    public string? PathOf(string? file) {
        return file is not null && IsFileName(file) && Path.Combine(Folder, file) is var path && File.Exists(path)
            ? path
            : null;
    }

    public string FreeId(ElementKind kind) {
        var stem = kind.ToString().ToLowerInvariant();
        for (var i = 1;; i++) {
            if (Elements.All(e => e.Id != $"{stem}-{i}")) return $"{stem}-{i}";
        }
    }

    /// <summary>The same with other pieces in the place of those with their IDs.</summary>
    public Design With(IReadOnlyList<Element> pieces) {
        return this with { Elements = [.. Elements.Select(e => pieces.FirstOrDefault(p => p.Id == e.Id) ?? e)] };
    }
}
