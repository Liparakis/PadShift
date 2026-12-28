namespace PadShift.Lab.Studio;

/// <summary>Pieces that were copied, for any design. Lost when PadShift closes.</summary>
internal sealed class PieceClipboard {
    private const double Beside = 20;
    private Design? _from;

    public bool IsEmpty => _from is null;

    /// <param name="design">Where the pieces are.</param>
    public void Copy(Design design, IReadOnlyList<Element> pieces) {
        _from = design with { Elements = pieces };
    }

    /// <summary>The copied pieces for another design, with their pictures and fonts put beside it.</summary>
    /// <exception cref="IOException">A file could not be copied.</exception>
    /// <exception cref="UnauthorizedAccessException">A file could not be copied.</exception>
    public IReadOnlyList<Element> PasteInto(Design design) {
        if (_from is null) return [];
        var isSame = _from.Id == design.Id;
        if (!isSame) {
            // Pictures have names that are never used twice. A font with the same name is the same font.
            foreach (var file in DesignShelf.UsedFiles(_from).Where(f => design.PathOf(f) is null)) {
                Directory.CreateDirectory(design.Folder);
                File.Copy(_from.PathOf(file)!, Path.Combine(design.Folder, file));
            }
        }

        var copies = Arranging.Copies(design, _from.Elements, isSame ? Beside : 0);
        // A page has one controller that can be used.
        return design.IsPage && design.UsedPad is null ? copies : [.. copies.Select(c => c with { IsUsed = false })];
    }
}
