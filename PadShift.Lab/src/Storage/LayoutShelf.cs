using System.Text.Json;
using PadShift.Lab.Arrangement;

namespace PadShift.Lab.Storage;

/// <summary>
///     What the user changed about each front page, and which one is in use, in <c>layout.json</c>. UI thread only.
/// </summary>
/// <remarks>
///     Layouts and blocks that this version does not know are kept. Version 1 held one page without a name, which is
///     Classic now. That file is kept beside the new one the first time it is replaced. A file that cannot be read, or
///     is from a newer version, is reported and never replaced.
/// </remarks>
internal sealed class LayoutShelf {
    private const int Version = 2;
    private static readonly JsonSerializerOptions Readable = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly string _path;
    private readonly bool _canSave = true;
    private readonly Dictionary<string, PageEntry> _pages = [];
    private string _used = Layout.Classic.Id;
    private bool _isOld;

    public LayoutShelf(string root, List<string> problems) {
        _path = Path.Combine(root, "layout.json");
        if (!File.Exists(_path)) return;
        try {
            if (new FileInfo(_path).Length > LabFolder.LargestFile) throw new JsonException("The file is too large.");
            var file = JsonSerializer.Deserialize<LayoutsFile>(File.ReadAllText(_path), Readable);
            switch (file) {
                case { Version: 1, Pieces: { } pieces }:
                    _isOld = true;
                    _pages[_used] = new PageEntry(pieces.ToDictionary(p => Block.Prefix + p.Key, p => p.Value));
                    break;
                case { Version: Version, Layouts: { } layouts }:
                    foreach (var (id, page) in layouts)
                        _pages[id] = page ?? throw new JsonException($"The layout {id} is empty.");
                    _used = file.Used ?? _used;
                    break;
                default:
                    throw new JsonException("The version is unknown.");
            }
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) {
            _canSave = false;
            problems.Add($"layout.json was not used and is kept as it is: {e.Message}");
        }

        if (Layout.All.All(l => l.Id != _used))
            problems.Add(Texts.Of("layout.not_in_this_version", _used));
    }

    /// <summary>The page in use. Classic when this version does not have the one that was chosen.</summary>
    public Layout Current => Layout.All.FirstOrDefault(l => l.Id == _used) ?? Layout.Classic;

    /// <summary>The places that the user gave to blocks on a page, by the ID of the block.</summary>
    public IReadOnlyDictionary<string, Place> ChangesOf(Layout layout) {
        return _pages.TryGetValue(layout.Id, out var page) ? page.Pieces ?? [] : [];
    }

    /// <summary>Chooses a page. It is written with the next <see cref="Save" />.</summary>
    public void Use(Layout layout) {
        _used = layout.Id;
    }

    public void Save(Layout layout, IReadOnlyDictionary<string, Place> changes) {
        // A file that could not be read is kept as it is. That was reported when it was read.
        if (!_canSave) return;
        _pages[layout.Id] = new PageEntry(new Dictionary<string, Place>(changes));
        if (_isOld) File.Copy(_path, Path.ChangeExtension(_path, ".v1.json"), true);
        _isOld = false;
        LabFolder.WriteSafely(_path, JsonSerializer.Serialize(new LayoutsFile(Version, _used, _pages), Readable));
    }

    /// <param name="Pieces">Where a block is, by its ID. Only those that the user changed.</param>
    private sealed record PageEntry(Dictionary<string, Place>? Pieces);

    /// <param name="Pieces">Only in version 1.</param>
    private sealed record LayoutsFile(
        int Version,
        string? Used = null,
        Dictionary<string, PageEntry>? Layouts = null,
        [property: System.Text.Json.Serialization.JsonIgnore(
            Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        )]
        Dictionary<string, Place>? Pieces = null
    );
}
