using PadShift.Lab.Arrangement;

namespace PadShift.Lab.Studio;

/// <summary>One of several pages of a design, or a panel that lies over the page below it.</summary>
/// <param name="Id">Unique in its design. Pieces name it, so it must never change.</param>
internal sealed record Sheet(string Id, string Name, bool IsPanel = false) {
    public const int Most = 20;

    public bool IsValid() {
        return Element.IsId(Id) && Name is { } name && OwnButton.IsName(name);
    }
}

/// <summary>What can be done with the pages of a design. Changes nothing itself.</summary>
internal static class Sheets {
    /// <summary>Adds an empty page or panel. What was there before there were several stays on the first
    /// page.</summary>
    public static (Design Design, string Added) Add(Design design, bool isPanel) {
        if (design.Sheets.Count == 0) {
            var first = NewOf(design, false);
            design = design with {
                Sheets = [first], Elements = [.. design.Elements.Select(e => e with { Sheet = first.Id })]
            };
        }

        var added = NewOf(design, isPanel);
        return (design with { Sheets = [.. design.Sheets, added] }, added.Id);
    }

    /// <summary>Adds a page with copies of everything that is on another one.</summary>
    public static (Design Design, string Added) Double(Design design, string id) {
        var original = design.Sheets.First(s => s.Id == id);
        var (more, added) = Add(design, original.IsPanel);
        var copies = Arranging.Copies(design, [.. design.Elements.Where(e => e.Sheet == id)], 0);
        return (more with { Elements = [.. more.Elements, .. copies.Select(c => c with { Sheet = added })] }, added);
    }

    /// <summary>Whether a page can go. One that is no panel has to stay.</summary>
    public static bool CanRemove(Design design, string id) {
        return design.Sheets.Any(s => s.Id != id && !s.IsPanel);
    }

    /// <summary>Removes a page with what is on it. Nothing leads to it any more.</summary>
    public static Design Remove(Design design, string id) {
        var link = WindowPages.LinkTo(id);
        return design with {
            Sheets = [.. design.Sheets.Where(s => s.Id != id)], Elements = [
                .. design.Elements.Where(e => e.Sheet != id).Select(e => e.Opens == link ? e with { Opens = null } : e)
            ]
        };
    }

    /// <summary>Makes a page the one that is open at the start.</summary>
    public static Design MakeFirst(Design design, string id) {
        return design with { Sheets = [.. design.Sheets.OrderBy(s => s.Id != id)] };
    }

    public static Design Rename(Design design, string id, string name) {
        return design with { Sheets = [.. design.Sheets.Select(s => s.Id == id ? s with { Name = name } : s)] };
    }

    private static Sheet NewOf(Design design, bool isPanel) {
        for (var i = 1;; i++) {
            var id = (isPanel ? "panel-" : "page-") + i;
            var name = isPanel ? Texts.Of("design.panel_number", i) : Texts.Of("design.page_number", i);
            if (design.Sheets.All(s => s.Id != id && s.Name != name)) return new Sheet(id, name, isPanel);
        }
    }
}
