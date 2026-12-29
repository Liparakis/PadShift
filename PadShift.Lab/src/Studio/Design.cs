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
    public const int MostElements = 600;

    /// <summary>How many can be seen at once.</summary>
    public const int MostShown = 200;

    public Size Size => new(Width, Height);

    /// <summary>Whether it is what lies on an empty page, and no block to add to others.</summary>
    public bool IsPage { get; init; }

    /// <summary>Whether it is laid out in every window anew. If not, it is enlarged as a whole.</summary>
    public bool Adapts { get; init; }

    /// <summary>Its pages and panels, the first page at the start. Empty while there is only one page.</summary>
    public IReadOnlyList<Sheet> Sheets { get; init; } = [];

    /// <summary>What the names in <see cref="Paint.Own" /> stand for.</summary>
    public IReadOnlyList<string> Colors { get; init; } = UsualColors;

    public static IReadOnlyList<string> UsualColors { get; } = [Paint.Accent, "#FF4FA3", "#3BC9FF", "#FFB347"];

    /// <summary>The ID of a page that is there: this one, or else the first. Null while there is only one.</summary>
    public string? PageOf(string? sheet) {
        return (Sheets.FirstOrDefault(s => s.Id == sheet && !s.IsPanel) ?? Sheets.FirstOrDefault(s => !s.IsPanel))?.Id;
    }

    /// <summary>
    ///     The same with only the pieces that are seen on a page, together with those on all pages. A panel only has
    ///     its own.
    /// </summary>
    /// <param name="sheet">Null for the first page.</param>
    public Design At(string? sheet) {
        if (Sheets.Count == 0) return this;
        var isPanel = Sheets.Any(s => s.Id == sheet && s.IsPanel);
        var id = isPanel ? sheet : PageOf(sheet);
        return this with { Elements = [.. Elements.Where(e => e.Sheet == id || (e.Sheet is null && !isPanel))] };
    }

    /// <summary>A piece with the colors of this design in the place of their names.</summary>
    public Element Colored(Element piece) {
        return piece with {
            Color = Of(piece.Color)!, LineColor = Of(piece.LineColor)!, Blend = Of(piece.Blend),
            Shadow = Of(piece.Shadow), On = In(piece.On), Selected = In(piece.Selected), Pressed = In(piece.Pressed)
        };

        Change? In(Change? change) {
            return change is null ? null : change with { Color = Of(change.Color), LineColor = Of(change.LineColor) };
        }

        string? Of(string? color) {
            for (var i = 0; i < Paint.Own.Count; i++)
                if (Paint.Own[i] == color) return Colors[i];
            return color;
        }
    }

    /// <summary>The controller on a page whose buttons can be selected, if it has one.</summary>
    public Element? UsedPad => IsPage
        ? Elements.FirstOrDefault(e => e is { Kind: ElementKind.Controller, IsUsed: true })
        : null;

    /// <summary>Whether everything in it can be used as it was read from a file.</summary>
    public bool IsValid() {
        return Name is { } name && OwnButton.IsName(name) && Width is >= 20 and <= 1280 && Height is >= 20 and <= 720 &&
               Elements is { Count: <= MostElements } && Elements.All(e => e?.IsValid() == true) &&
               Elements.DistinctBy(e => e.Id).Count() == Elements.Count && Elements.All(IsOnAPage) &&
               Colors.Count == Paint.Own.Count && Colors.All(c => Paint.IsValid(c) && !Paint.Own.Contains(c)) &&
               Sheets.Count <= Sheet.Most && Sheets.All(s => s?.IsValid() == true) &&
               Sheets.DistinctBy(s => s.Id).Count() == Sheets.Count &&
               (Sheets.Count == 0 ? Elements.Count <= MostShown
                   : IsPage && Sheets.Any(s => !s.IsPanel) && Sheets.All(s => At(s.Id).Elements.Count <= MostShown));
    }

    /// <summary>Whether the page it is on and the one it leads to are there.</summary>
    public bool IsOnAPage(Element piece) {
        return IsThere(piece.Sheet) && IsThere(WindowPages.SheetOf(piece.Opens));

        bool IsThere(string? sheet) => sheet is null || Sheets.Any(s => s?.Id == sheet);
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
        return this with {
            Elements = [
                .. Elements.Select(e => pieces.FirstOrDefault(p => p.Id == e.Id) ?? e).Select(e => e.Fills
                    ? e with { X = 0, Y = 0, Width = Width, Height = Height, Turn = 0 }
                    : e
                )
            ]
        };
    }

    /// <summary>The same with some pieces in another order. All others stay between them where they are.</summary>
    public Design InOrder(IReadOnlyList<Element> pieces) {
        var next = new Queue<Element>(pieces);
        var ids = pieces.Select(p => p.Id).ToHashSet();
        return this with { Elements = [.. Elements.Select(e => ids.Contains(e.Id) ? next.Dequeue() : e)] };
    }
}
