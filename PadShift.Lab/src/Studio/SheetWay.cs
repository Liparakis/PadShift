namespace PadShift.Lab.Studio;

/// <summary>Which page of a design is open, whether a panel lies over it, and the way back.</summary>
/// <remarks>UI thread only. Remembers one design, and starts again when another one is shown.</remarks>
internal sealed class SheetWay {
    private const int Longest = 20;
    private readonly List<string> _before = [];
    private string? _design, _page, _panel;

    /// <summary>What is open. A page that is gone since then is not.</summary>
    public (Design Page, Design? Panel) Of(Design design) {
        if (_design != design.Id) Start(design, null);
        return (design.At(_page), design.Sheets.Any(s => s.Id == _panel) ? design.At(_panel) : null);
    }

    /// <summary>Opens a design at a page or panel, without a way back.</summary>
    /// <param name="sheet">Null for its first page.</param>
    public void Start(Design design, string? sheet) {
        _before.Clear();
        (_design, _page, _panel) = (design.Id, null, null);
        if (sheet is not null) Go(design, sheet);
        _before.Clear();
    }

    public void Go(Design design, string id) {
        if (_design != design.Id) Start(design, null);
        if (design.Sheets.FirstOrDefault(s => s.Id == id) is not { } sheet) return;
        if (sheet.IsPanel) {
            _panel = id;
            return;
        }

        var now = design.PageOf(_page);
        if (now is not null && now != id) _before.Add(now);
        if (_before.Count > Longest) _before.RemoveAt(0);
        (_page, _panel) = (id, null);
    }

    /// <summary>Closes the panel, or goes to the page before.</summary>
    /// <returns>False when there is nowhere to go.</returns>
    public bool Back(Design design) {
        if (_design != design.Id) return false;
        if (design.Sheets.Any(s => s.Id == _panel)) {
            _panel = null;
            return true;
        }

        _before.RemoveAll(p => design.Sheets.All(s => s.Id != p));
        if (_before.Count == 0) return false;
        _page = _before[^1];
        _before.RemoveAt(_before.Count - 1);
        return true;
    }
}
