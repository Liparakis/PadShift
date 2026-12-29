using PadShift.Lab.Shell;

namespace PadShift.Lab.Arrangement;

/// <summary>
///     A front page: one that comes with PadShift, or one the user made from it. What the user changes about its
///     places is
///     kept apart, see <see cref="DeskLayout" />.
/// </summary>
/// <param name="Id">Saved, so it must never change.</param>
/// <param name="Places">Its blocks by ID, from the back to the front.</param>
/// <param name="Name">In the language in use.</param>
internal sealed record Layout(
    string Id,
    Func<string> Name,
    IReadOnlyList<(string Block, Place Place)> Places
) {
    public const string Prefix = "padshift:layout/";
    public const string OwnPrefix = "user:layout/";

    /// <summary>The ID of a page that PadShift had until beta 24. Pages made from it are made from <see cref="Default" />
    /// now.</summary>
    public const string Classic = Prefix + "classic";

    /// <summary>Whether the user made it.</summary>
    public bool IsOwn => Id.StartsWith(OwnPrefix, StringComparison.Ordinal);

    /// <summary>The one page that comes with PadShift.</summary>
    public static Layout Default { get; } = new(
        Prefix + "stage", () => Texts.Of("layout.default"), [(Block.Stage, new Place(0, 0)), (Block.Tabs, new Place(30, 14))]
    );

    /// <summary>What an empty page is made from. It is no page to choose, since each one is drawn on by the
    /// user.</summary>
    public static Layout Blank { get; } = new(
        Prefix + "blank", () => Texts.Of("page_menu.empty"),
        [(Block.Paper, new Place(0, 0)), (Block.Tabs, new Place(30, 14))]
    );

    public static IReadOnlyList<Layout> All { get; } = [Default];

    /// <summary>The page with this ID that others can be made from, or null when this version has none.</summary>
    public static Layout? Origin(string? id) {
        return id == Classic ? Default : All.Append(Blank).FirstOrDefault(l => l.Id == id);
    }

    /// <summary>The places of a page as they are on the one it is made from now. Classic had three widgets that Default
    /// only shows when they are put there.</summary>
    /// <param name="origin">What the page was made from when it was saved.</param>
    public static Dictionary<string, Place> PlacesFrom(string? origin, IReadOnlyDictionary<string, Place> places) {
        var here = new Dictionary<string, Place>(places);
        if (origin != Classic) return here;
        here.TryAdd(Block.Movement, new Place(40, 506));
        here.TryAdd(Block.Pointer, new Place(381, 506));
        here.TryAdd(Block.Profiles, new Place(918, 506));
        return here;
    }

    public bool IsBlank => Places.Any(p => p.Block == Block.Paper);

    /// <summary>
    ///     A piece for every block: first those of this layout, then the other widgets, hidden in the middle. So a
    ///     block that
    ///     is new can be added to any page, and never shows up on one by itself.
    /// </summary>
    public Piece[] Build(IReadOnlyList<Block> blocks, Func<Block, Screen> create) {
        var own = Places.Select(p => (Block: blocks.Single(b => b.Id == p.Block), p.Place));
        var others = blocks.Where(b =>
            b.Kind == BlockKind.Widget && Places.All(p => p.Block != b.Id)).Select(b => (Block: b, Middle(b)));
        return [.. own.Concat(others).Select(p => new Piece(p.Block, create(p.Block), p.Item2))];
    }

    private static Place Middle(Block block) => new(
        (DeskLayout.Sheet.Width - block.Size.Width) / 2, (DeskLayout.Sheet.Height - block.Size.Height) / 2,
        IsHidden: true
    );
}
