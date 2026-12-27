namespace PadShift.Lab.Arrangement;

/// <summary>A front page as it comes with PadShift. What the user changes about it is kept apart, see <see cref="DeskLayout" />.</summary>
/// <param name="Id">Saved, so it must never change.</param>
/// <param name="Places">Its blocks by ID, from the back to the front.</param>
internal sealed record Layout(string Id, IReadOnlyList<(string Block, Place Place)> Places) {
    public const string Prefix = "padshift:layout/";

    public static Layout Classic { get; } = new(
        Prefix + "classic",
        [
            (Block.Controller, new Place(140, 22)), (Block.Movement, new Place(40, 506)),
            (Block.Pointer, new Place(381, 506)), (Block.Profiles, new Place(918, 506)),
            (Block.Tools, new Place(930, 14))
        ]
    );

    public static IReadOnlyList<Layout> All { get; } = [Classic];

    /// <summary>
    ///     A piece for every block: first those of this layout, then the others, hidden in the middle. So a block that
    ///     is new can be added to any page, and never shows up on one by itself.
    /// </summary>
    public Piece[] Build(IReadOnlyList<Block> blocks, Func<Block, Shell.Screen> create) {
        var own = Places.Select(p => (Block: blocks.Single(b => b.Id == p.Block), p.Place));
        var others = blocks.Where(b => Places.All(p => p.Block != b.Id)).Select(b => (Block: b, Middle(b)));
        return [.. own.Concat(others).Select(p => new Piece(p.Block, create(p.Block), p.Item2))];
    }

    private static Place Middle(Block block) => new(
        (DeskLayout.Sheet.Width - block.Size.Width) / 2, (DeskLayout.Sheet.Height - block.Size.Height) / 2,
        IsHidden: true
    );
}
