using PadShift.Lab.Studio;

namespace PadShift.Lab.Dialogs;

/// <summary>What can be set about where a piece of a design is.</summary>
internal sealed class PlaceRows(StudioDialog studio, PieceRows all) {
    public List<RowScreen.Line> Build(Element piece) {
        var (width, height) = ((int) studio.Design.Width, (int) studio.Design.Height);
        List<RowScreen.Line> rows = [];
        if (studio.Design.IsPage && piece.Kind is (ElementKind.Box or ElementKind.Picture))
            rows.Add(
                studio.PickRow(
                    "fills", Texts.Of("design.fills"), [Texts.Of("design.its_place"), Texts.Of("design.the_window")],
                    piece.Fills ? 1 : 0, i => studio.Fill(i == 1)
                )
            );
        if (studio.Design.Sheets.Any(s => s.Id == studio.Sheet && !s.IsPanel))
            rows.Add(
                studio.PickRow(
                    "sheet", Texts.Of("design.seen_on"), [Texts.Of("design.this_page"), Texts.Of("design.all_pages")],
                    piece.Sheet is null ? 1 : 0, i => studio.Set(p => p with { Sheet = i == 1 ? null : studio.Sheet })
                )
            );
        if (piece.Fills) return rows;
        if (CanFit(piece)) {
            rows.Add(
                studio.PickRow(
                    "fits", Texts.Of("design.place"),
                    [
                        Texts.Of("design.its_place"),
                        Texts.Of(piece.Kind == ElementKind.Text ? "design.beside_its_button" : "design.fit_controller")
                    ], piece.Fits ? 1 : 0, i => studio.Put([(i == 1 ? piece : studio.Placed[0]) with { Fits = i == 1 }])
                )
            );
            // The controller says where it goes.
            if (piece is { Fits: true, Kind: ElementKind.Text }) return rows;
        }

        rows.AddRange(
            [
                all.Slide(
                    "x", Texts.Of("design.from_the_left"), -200, width, 1, 0, piece.X, (p, v) => p with { X = v }
                ),
                all.Slide(
                    "y", Texts.Of("design.from_the_top"), -200, height, 1, 0, piece.Y, (p, v) => p with { Y = v }
                ),
                all.Slide(
                    "width", Texts.Of("design.width"), 1, width + 400, 1, 100, piece.Width,
                    (p, v) => p with { Width = v }
                ),
                all.Slide(
                    "height", Texts.Of("design.height"), 1, height + 400, 1, 100, piece.Height,
                    (p, v) => p with { Height = v }
                ),
                all.Slide(
                    "turn", Texts.Of("design.turn"), -180, 180, 5, 0, piece.Turn, (p, v) => p with { Turn = v }, "°"
                )
            ]
        );
        if (studio.Design.IsPage)
            rows.Add(
                all.Cycle(
                    "edge", Texts.Of("design.stays_at"), [.. Enum.GetNames<Edge>()], piece.Edge.ToString(), NameOf,
                    v => studio.Set(p => p with { Edge = Enum.Parse<Edge>(v ?? nameof(Edge.None)) })
                )
            );
        if (studio.Design is { IsPage: true, Adapts: true })
            rows.Add(
                all.Cycle(
                    "grows", Texts.Of("design.grows_with"), [.. Enum.GetNames<Growth>()],
                    piece.Grows.ToString(), GrowthOf,
                    v => studio.Set(p => p with { Grows = Enum.Parse<Growth>(v ?? nameof(Growth.None)) })
                )
            );
        return rows;
    }

    private static string GrowthOf(string? growth) {
        return growth switch {
            nameof(Growth.Wide) => Texts.Of("design.grows_wide"), nameof(Growth.High) => Texts.Of("design.grows_high"),
            nameof(Growth.Both) => Texts.Of("design.grows_both"), _ => Texts.Of("design.grows_not")
        };
    }

    // Only a page has buttons to go by.
    private bool CanFit(Element piece) {
        return studio.Design.IsPage && (piece is { Kind: ElementKind.Controller, IsUsed: true } || (
            piece.Kind == ElementKind.Text && LiveValue.ButtonOf(piece.Button) is not null
        ));
    }

    private static string NameOf(string? edge) {
        return edge switch {
            nameof(Edge.Left) => Texts.Of("design.left"), nameof(Edge.Right) => Texts.Of("design.right"),
            nameof(Edge.Top) => Texts.Of("design.top"), nameof(Edge.Bottom) => Texts.Of("design.bottom"),
            nameof(Edge.TopLeft) => Texts.Of("design.top_left"), nameof(Edge.TopRight) => Texts.Of("design.top_right"),
            nameof(Edge.BottomLeft) => Texts.Of("design.bottom_left"),
            nameof(Edge.BottomRight) => Texts.Of("design.bottom_right"), _ => Texts.Of("design.no_edge")
        };
    }
}
