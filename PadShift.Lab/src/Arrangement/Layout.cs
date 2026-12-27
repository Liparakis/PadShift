using PadShift.Lab.Shell;

namespace PadShift.Lab.Arrangement;

/// <summary>A front page as it comes with PadShift. What the user changes about it is kept apart, see <see cref="DeskLayout" />.</summary>
/// <param name="Id">Saved, so it must never change.</param>
/// <param name="Places">Its blocks by ID, from the back to the front.</param>
/// <param name="Name">In the language in use.</param>
/// <param name="Style">What it is made to look like.</param>
internal sealed record Layout(
    string Id,
    Func<string> Name,
    Style Style,
    IReadOnlyList<(string Block, Place Place)> Places
) {
    public const string Prefix = "padshift:layout/";

    public static Layout Classic { get; } = new(
        Prefix + "classic", () => Texts.Of("layout.classic"), Style.Classic,
        [
            (Block.Controller, new Place(140, 22)), (Block.Movement, new Place(40, 506)),
            (Block.Pointer, new Place(381, 506)), (Block.Profiles, new Place(918, 506)),
            (Block.Tools, new Place(930, 14))
        ]
    );

    public static Layout New { get; } = new(
        Prefix + "stage", () => Texts.Of("layout.new"), Style.Stage,
        [(Block.Stage, new Place(0, 0)), (Block.Tabs, new Place(30, 14))]
    );

    public static IReadOnlyList<Layout> All { get; } = [New, Classic];

    /// <summary>
    ///     A piece for every block: first those of this layout, then the other widgets, hidden in the middle. So a block that
    ///     is new can be added to any page, and never shows up on one by itself.
    /// </summary>
    public Piece[] Build(IReadOnlyList<Block> blocks, Func<Block, Screen> create) {
        var own = Places.Select(p => (Block: blocks.Single(b => b.Id == p.Block), p.Place));
        var others = blocks.Where(b => b.Kind == BlockKind.Widget && Places.All(p => p.Block != b.Id)).Select(b => (Block: b, Middle(b)));
        return [.. own.Concat(others).Select(p => new Piece(p.Block, create(p.Block), p.Item2))];
    }

    private static Place Middle(Block block) => new(
        (DeskLayout.Sheet.Width - block.Size.Width) / 2, (DeskLayout.Sheet.Height - block.Size.Height) / 2,
        IsHidden: true
    );
}
