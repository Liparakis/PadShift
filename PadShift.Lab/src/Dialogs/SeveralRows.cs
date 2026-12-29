using PadShift.Lab.Studio;

namespace PadShift.Lab.Dialogs;

/// <summary>What can be done with several pieces of a design at once.</summary>
internal sealed class SeveralRows(StudioDialog studio) {
    /// <summary>Selects the chosen pieces together from now on, or no longer.</summary>
    public void Group() {
        var pieces = studio.Pieces;
        var group = IsGroup(pieces) ? null : Arranging.NewGroup();
        studio.Put([.. pieces.Select(p => p with { Group = group })]);
    }

    private static bool IsGroup(IReadOnlyList<Element> pieces) {
        return pieces[0].Group is { } group && pieces.All(p => p.Group == group);
    }

    public List<RowScreen.Line> Build(IReadOnlyList<Element> pieces) {
        List<RowScreen.Line> rows = [
            LineUp("across", Texts.Of("design.line_up"), true,
                [Texts.Of("design.left"), Texts.Of("design.middle"), Texts.Of("design.right")]),
            LineUp("down", "", false,
                [Texts.Of("design.top"), Texts.Of("design.middle"), Texts.Of("design.bottom")])
        ];
        if (pieces.Count > 2)
            rows.AddRange(
                [
                    studio.WordRow(
                        "spread-across", Texts.Of("design.same_gaps_across"), "", () =>
                            studio.Put(Arranging.Spread(studio.Placed, true))
                    ),
                    studio.WordRow(
                        "spread-down", Texts.Of("design.same_gaps_down"), "", () =>
                            studio.Put(Arranging.Spread(studio.Placed, false))
                    )
                ]
            );
        rows.Add(
            studio.WordRow("group", Texts.Of(IsGroup(pieces) ? "design.ungroup" : "design.group"), "", Group)
        );
        return rows;

        RowScreen.Line LineUp(string id, string name, bool isAcross, string[] sides) {
            var row = studio.PickRow(
                "line-up-" + id, name, sides,
                Arranging.LinedUp(studio.Placed, isAcross) is { } side ? (int) side : -1,
                i => studio.Put(Arranging.LineUp(studio.Placed, isAcross, (Side) i))
            );
            // There is no usual value to go back to.
            return row with {
                Step = way => {
                    if (way != 0) row.Step(way);
                }
            };
        }
    }
}
