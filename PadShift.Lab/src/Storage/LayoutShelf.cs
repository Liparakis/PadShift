using System.Text.Json;
using System.Text.Json.Serialization;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Profiles;
using PadShift.Lab.Sharing;

namespace PadShift.Lab.Storage;

/// <summary>
///     What the user changed about each front page, which one is in use, and the buttons the user made, in
///     <c>layout.json</c>. UI thread only.
/// </summary>
/// <remarks>
///     Layouts and blocks that this version does not know are kept. Version 1 held one page without a name, which was
///     called Classic later. That page is gone: its entry is kept, those made from it are made from the default page now,
///     and so is what was chosen for an app. A file from before that is kept beside the new one the first time it is
///     replaced. One that cannot be read, or is from a newer version, is reported and never replaced.
/// </remarks>
internal sealed class LayoutShelf {
    private const int Version = 2;
    private static readonly JsonSerializerOptions Readable = new(JsonSerializerDefaults.Web) {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, false) }
    };

    private readonly string _path;
    private readonly bool _canSave = true;
    private const int MostOwn = 40;
    private const int MostApps = 500;
    private readonly List<OwnButton> _buttons = [];
    private readonly List<Layout> _layouts = [.. Layout.All];
    private readonly Dictionary<string, PageEntry> _pages = [];
    private readonly SortedDictionary<string, string> _apps = new(StringComparer.Ordinal);

    // The page on the front. It differs from the usual one while an app with its own page was last in use.
    private string _shown = Layout.Default.Id;

    // What the file from before a change of its content is kept as, once it is replaced.
    private string? _before;

    public LayoutShelf(string root, List<string> problems) {
        _path = Path.Combine(root, "layout.json");
        if (!File.Exists(_path)) return;
        try {
            if (new FileInfo(_path).Length > LabFolder.LargestFile) throw new JsonException("The file is too large.");
            var file = JsonSerializer.Deserialize<LayoutsFile>(File.ReadAllText(_path), Readable);
            switch (file) {
                case { Version: 1, Pieces: { } pieces }:
                    _before = ".v1.json";
                    _pages[Layout.Classic] = new PageEntry(pieces.ToDictionary(p => Block.Prefix + p.Key, p => p.Value));
                    break;
                case { Version: Version, Layouts: { } layouts }:
                    foreach (var (id, page) in layouts)
                        Read(id, page ?? throw new JsonException($"The layout {id} is empty."));
                    Usual = Renewed(file.Used) ?? Usual;
                    if (file.Apps is { } apps) {
                        if (apps.Count > MostApps || apps.Any(a => a.Value is null))
                            throw new JsonException("The apps are not valid.");
                        foreach (var (app, page) in apps) _apps[app] = Renewed(page)!;
                    }


                    Author = file.Author is { } author && OwnButton.IsName(author) ? author : null;
                    if (file.Buttons is { } buttons) {
                        if (buttons.Count > OwnButton.Most || buttons.Any(b => b?.IsValid() != true) ||
                            buttons.DistinctBy(b => b.Id).Count() < buttons.Count)
                            throw new JsonException("A button is not valid.");
                        _buttons.AddRange(buttons);
                    }

                    break;
                default:
                    throw new JsonException("The version is unknown.");
            }
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) {
            _canSave = false;
            _pages.Clear();
            _apps.Clear();
            _layouts.RemoveAll(l => l.IsOwn);
            problems.Add($"layout.json was not used and is kept as it is: {e.Message}");
        }

        _shown = Usual;
        if (_layouts.All(l => l.Id != Usual))
            problems.Add(Texts.Of("layout.not_in_this_version", Usual));
    }

    // The default page for one that is gone.
    private string? Renewed(string? page) {
        if (page != Layout.Classic) return page;
        _before = ".classic.json";
        return Layout.Default.Id;
    }

    /// <summary>What the user wants to be called in pages they share. Written with the next <see cref="Save"
    /// />.</summary>
    public string? Author { get; set; }

    /// <summary>The ID of the page for every app without one of its own. Written with the next <see cref="Save"
    /// />.</summary>
    public string Usual { get; set; } = Layout.Default.Id;

    /// <summary>The ID of the page of each app, or kind of apps, that has one of its own.</summary>
    /// <remarks>Never part of a shared page, since it tells which apps someone uses.</remarks>
    public IReadOnlyDictionary<string, string> Apps => _apps;

    /// <summary>Gives an app, or a kind of apps, a page of its own, or none for null. Written with the next <see
    /// cref="Save" />.</summary>
    public void Give(string app, Layout? page) {
        if (page is null) _apps.Remove(app);
        else if (_apps.Count < MostApps || _apps.ContainsKey(app)) _apps[app] = page.Id;
    }

    /// <summary>The page to show for an app: its own, the one of its kind, or the usual one.</summary>
    public Layout PageFor(string app) {
        return Find(_apps.GetValueOrDefault(app)) ??
               Find(AppCategories.OfApp(app) is { } kind ? _apps.GetValueOrDefault(kind.Id) : null) ??
               Find(Usual) ?? Layout.Default;
    }

    private Layout? Find(string? id) {
        return _layouts.FirstOrDefault(l => l.Id == id);
    }

    /// <summary>The page on the front. The default one when this version does not have the one that was chosen.</summary>
    public Layout Current => Find(_shown) ?? Layout.Default;

    /// <summary>Every page there is to choose from: those of PadShift, then the user's own.</summary>
    public IReadOnlyList<Layout> Layouts => _layouts;

    public bool HasRoom => _layouts.Count < Layout.All.Count + MostOwn;

    /// <summary>Makes a page like this one, with everything the user changed about it. The next save writes
    /// it.</summary>
    public Layout Copy(Layout from, string name) {
        return Add(name, OriginOf(from), ChangesOf(from), SkinOf(from), MakerOf(from));
    }

    /// <summary>The ID of the page of PadShift that this one is or was made from.</summary>
    public string OriginOf(Layout layout) {
        return _pages.GetValueOrDefault(layout.Id)?.Base ?? layout.Id;
    }

    /// <summary>The ID of the skin that came with a page, if one did.</summary>
    public string? SkinOf(Layout layout) => _pages.GetValueOrDefault(layout.Id)?.Skin;

    /// <summary>Adds a page of the user's own. The next save writes it.</summary>
    /// <param name="origin">The ID of a page of PadShift.</param>
    /// <param name="skin">The ID of the skin that came with it, if one did.</param>
    /// <param name="maker">Who made it first, if someone else did and said so.</param>
    /// <param name="arrival">Where it came from, if it was added from a file.</param>
    public Layout Add(
        string name,
        string origin,
        IReadOnlyDictionary<string, Place> places,
        string? skin = null,
        string? maker = null,
        Arrival? arrival = null
    ) {
        Read(
            Layout.OwnPrefix + Guid.NewGuid().ToString("N")[..12],
            new PageEntry(
                new Dictionary<string, Place>(places), name, origin, Skin: skin, Maker: maker, Arrival: arrival
            )
        );
        return _layouts[^1];
    }

    /// <summary>Who made a page first, if someone else did and said so.</summary>
    public string? MakerOf(Layout layout) => _pages.GetValueOrDefault(layout.Id)?.Maker;

    /// <summary>Where a page came from, if it was added from a file.</summary>
    public Arrival? ArrivalOf(Layout layout) => _pages.GetValueOrDefault(layout.Id)?.Arrival;

    /// <summary>The page that an earlier edition of a shared one was added as, or null.</summary>
    /// <param name="sharedId">What the file calls the page.</param>
    public Layout? AddedAs(string? sharedId) {
        return sharedId is null ? null : _layouts.LastOrDefault(l => ArrivalOf(l)?.Id == sharedId);
    }

    /// <summary>Forgets one of the user's own pages, and lets another take its place wherever it was
    /// chosen.</summary>
    public void Replace(Layout layout, Layout with) {
        if (Usual == layout.Id) Usual = with.Id;
        foreach (var app in _apps.Where(a => a.Value == layout.Id).Select(a => a.Key).ToList()) _apps[app] = with.Id;
        Remove(layout);
    }

    /// <summary>Whether a block is seen on any page.</summary>
    public bool IsShown(string block) {
        return _pages.Values.Any(p => p.Pieces?.TryGetValue(block, out var place) == true && !place.IsHidden);
    }

    public void Rename(Layout layout, string name) {
        var (at, page) = (_layouts.FindIndex(l => l.Id == layout.Id), _pages[layout.Id] with { Name = name });
        (_pages[layout.Id], _layouts[at]) = (page, layout with { Name = () => name });
    }

    /// <summary>Forgets one of the user's own pages. The default page takes its place.</summary>
    public void Remove(Layout layout) {
        var next = Layout.Default.Id;
        if (Usual == layout.Id) Usual = next;
        if (_shown == layout.Id) _shown = next;
        foreach (var app in _apps.Where(a => a.Value == layout.Id).Select(a => a.Key).ToList()) _apps.Remove(app);
        _layouts.RemoveAll(l => l.Id == layout.Id);
        _pages.Remove(layout.Id);
    }

    /// <summary>Which edition of a page the next shared file has.</summary>
    public int NextEditionOf(Layout layout) {
        return Math.Clamp((_pages.GetValueOrDefault(layout.Id)?.Edition ?? 0) + 1, 1, SharedLook.MostEditions);
    }

    /// <summary>What a page is called in every file it is saved to, or null before the first one.</summary>
    public string? SharedIdOf(Layout layout) => _pages.GetValueOrDefault(layout.Id)?.SharedId;

    /// <summary>Remembers that a page was saved to a file. Written with the next <see cref="Save" />.</summary>
    /// <param name="sharedId">What the file calls it.</param>
    public void CountEdition(Layout layout, string? sharedId) {
        _pages[layout.Id] = (_pages.GetValueOrDefault(layout.Id) ?? new PageEntry([])) with {
            Edition = NextEditionOf(layout), SharedId = sharedId
        };
    }

    /// <summary>The buttons the user made. Every page can show them.</summary>
    public IReadOnlyList<OwnButton> Buttons => _buttons;

    /// <summary>Adds a button, or replaces the one with its ID. Written with the next <see cref="Save" />.</summary>
    public void Keep(OwnButton button) {
        var at = _buttons.FindIndex(b => b.Id == button.Id);
        if (at < 0) _buttons.Add(button);
        else _buttons[at] = button;
    }

    /// <summary>Forgets a button and its place on every page. Written with the next <see cref="Save" />.</summary>
    public void Remove(OwnButton button) {
        _buttons.RemoveAll(b => b.Id == button.Id);
        Forget(button.Id);
    }

    /// <summary>Forgets the place of a block on every page. Written with the next <see cref="Save" />.</summary>
    public void Forget(string block) {
        foreach (var page in _pages.Values) page.Pieces?.Remove(block);
    }

    /// <summary>The places that the user gave to blocks on a page, by the ID of the block.</summary>
    public IReadOnlyDictionary<string, Place> ChangesOf(Layout layout) {
        return _pages.TryGetValue(layout.Id, out var page) ? page.Pieces ?? [] : [];
    }

    /// <summary>Chooses a page. It is written with the next <see cref="Save" />.</summary>
    public void Use(Layout layout) {
        Usual = _shown = layout.Id;
    }

    public void Save(Layout layout, IReadOnlyDictionary<string, Place> changes) {
        var places = new Dictionary<string, Place>(changes);
        _pages[layout.Id] = _pages.TryGetValue(layout.Id, out var page)
            ? page with { Pieces = places }
            : new PageEntry(places);
        // A file that could not be read is kept as it is. That was reported when it was read.
        if (!_canSave) return;
        if (_before is not null) File.Copy(_path, Path.ChangeExtension(_path, _before), true);
        _before = null;
        LabFolder.WriteSafely(
            _path, JsonSerializer.Serialize(
                new LayoutsFile(Version, Usual, _pages, _buttons, Author: Author, Apps: _apps.Count > 0 ? _apps : null),
                Readable
            )
        );
    }

    private void Read(string id, PageEntry page) {
        if (page.Base is { } was && Renewed(was) is var now && now != was)
            page = page with { Base = now, Pieces = Layout.PlacesFrom(was, page.Pieces ?? []) };
        _pages[id] = page;
        if (!id.StartsWith(Layout.OwnPrefix, StringComparison.Ordinal)) return;
        if (page.Name is not { } name || !OwnButton.IsName(name))
            throw new JsonException($"The name of {id} is not valid.");
        // One that was made from a page of a newer version is kept, but cannot be shown.
        if (Layout.Origin(page.Base) is { } origin)
            _layouts.Add(origin with { Id = id, Name = () => name });
    }

    /// <param name="Pieces">Where a block is, by its ID. Only those that the user changed.</param>
    /// <param name="Name">Only for the user's own pages.</param>
    /// <param name="Base">The page of PadShift that one of the user's own was made from.</param>
    /// <param name="Skin">The skin that came with it, if one did.</param>
    /// <param name="Edition">The last one that was saved to a file, if any.</param>
    /// <param name="SharedId">What it is called in the files it was saved to, if any.</param>
    /// <param name="Maker">Who made it first, if someone else did and said so.</param>
    /// <param name="Arrival">Where it came from, if it was added from a file.</param>
    private sealed record PageEntry(
        Dictionary<string, Place>? Pieces,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? Name = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? Base = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        int? Edition = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? Skin = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? SharedId = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? Maker = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        Arrival? Arrival = null
    );

    /// <param name="Pieces">Only in version 1.</param>
    private sealed record LayoutsFile(
        int Version,
        string? Used = null,
        Dictionary<string, PageEntry>? Layouts = null,
        List<OwnButton>? Buttons = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        Dictionary<string, Place>? Pieces = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? Author = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        SortedDictionary<string, string>? Apps = null
    );
}
