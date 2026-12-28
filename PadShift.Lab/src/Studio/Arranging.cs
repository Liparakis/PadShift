using Avalonia;

namespace PadShift.Lab.Studio;

/// <summary>What can be done with several pieces of a design at once. Changes nothing itself.</summary>
/// <remarks>Goes by the boxes of the pieces as they are without being turned.</remarks>
internal static class Arranging {
    /// <summary>The box around all of them.</summary>
    public static Rect BoxOf(IReadOnlyList<Element> pieces) {
        var (left, top) = (pieces.Min(p => p.X), pieces.Min(p => p.Y));
        return new Rect(left, top, pieces.Max(p => p.X + p.Width) - left, pieces.Max(p => p.Y + p.Height) - top);
    }

    /// <summary>The IDs of a piece and of all that are in a group with it.</summary>
    public static IReadOnlyList<string> GroupOf(Design design, string id) {
        var group = design.Elements.FirstOrDefault(e => e.Id == id)?.Group;
        return group is null ? [id] : [.. design.Elements.Where(e => e.Group == group).Select(e => e.Id)];
    }

    public static IReadOnlyList<Element> Move(IReadOnlyList<Element> pieces, double right, double down) {
        return [.. pieces.Select(p => p with { X = p.X + right, Y = p.Y + down })];
    }

    /// <summary>Makes them larger or smaller together, from a point that stays where it is.</summary>
    public static IReadOnlyList<Element> Scale(IReadOnlyList<Element> pieces, Point still, double by) {
        return [
            .. pieces.Select(p => p with {
                    X = Math.Round(still.X + (p.X - still.X) * by, 1), Y = Math.Round(
                        still.Y + (p.Y - still.Y) * by, 1
                    ),
                    Width = Math.Max(1, Math.Round(p.Width * by, 1)), Height = Math.Max(
                        1, Math.Round(p.Height * by, 1)
                    ),
                    Size = Math.Clamp((int) Math.Round(p.Size * by), 4, 400),
                    Round = Math.Min(2000, (int) Math.Round(p.Round * by))
                }
            )
        ];
    }

    /// <summary>Lines them up at an edge or the middle of the box around them.</summary>
    /// <param name="isAcross">Left, middle, or right. Otherwise top, middle, or bottom.</param>
    public static IReadOnlyList<Element> LineUp(IReadOnlyList<Element> pieces, bool isAcross, Side side) {
        var box = BoxOf(pieces);
        return [
            .. pieces.Select(p => isAcross
                ? p with { X = Placed(box.X, box.Width, p.Width) }
                : p with { Y = Placed(box.Y, box.Height, p.Height) }
            )
        ];

        double Placed(double start, double room, double size) {
            return Math.Round(start + (room - size) * (int) side / 2, 1);
        }
    }

    /// <summary>Where they are lined up already, or null.</summary>
    public static Side? LinedUp(IReadOnlyList<Element> pieces, bool isAcross) {
        foreach (var side in Enum.GetValues<Side>())
            if (LineUp(pieces, isAcross, side).Zip(pieces).All(p =>
                Math.Abs(p.First.X - p.Second.X) + Math.Abs(p.First.Y - p.Second.Y) < 0.2
            )) return side;
        return null;
    }

    /// <summary>Gives them the same gaps. The first and the last stay where they are.</summary>
    public static IReadOnlyList<Element> Spread(IReadOnlyList<Element> pieces, bool isAcross) {
        if (pieces.Count < 3) return pieces;
        var box = BoxOf(pieces);
        var gap = ((isAcross ? box.Width : box.Height) - pieces.Sum(p => isAcross ? p.Width : p.Height)) /
                  (pieces.Count - 1);
        var (at, placed) = (isAcross ? box.X : box.Y, new Dictionary<string, Element>());
        // By their middles, since a large one can start before a small one that lies on it.
        foreach (var piece in pieces.OrderBy(p => isAcross ? p.X + p.Width / 2 : p.Y + p.Height / 2)) {
            placed[piece.Id] = isAcross ? piece with { X = Math.Round(at, 1) } : piece with { Y = Math.Round(at, 1) };
            at += (isAcross ? piece.Width : piece.Height) + gap;
        }

        return [.. pieces.Select(p => placed[p.Id])];
    }

    /// <summary>Copies for a design, with IDs and groups that it does not have yet.</summary>
    public static IReadOnlyList<Element> Copies(Design design, IReadOnlyList<Element> pieces, double beside) {
        var groups = new Dictionary<string, string>();
        var added = new List<Element>();
        foreach (var piece in pieces) {
            var id = (design with { Elements = [.. design.Elements, .. added] }).FreeId(piece.Kind);
            var group = piece.Group is not { } old ? null
                : groups.TryGetValue(old, out var known) ? known : groups[old] = NewGroup();
            added.Add(piece with { Id = id, Group = group, X = piece.X + beside, Y = piece.Y + beside });
        }

        return added;
    }

    public static string NewGroup() {
        return "group-" + Guid.NewGuid().ToString("N")[..8];
    }

    /// <summary>One step to the front or the back, past the next piece that is not one of them.</summary>
    public static Design Reorder(Design design, IReadOnlyCollection<string> ids, int way) {
        var order = design.Elements.ToList();
        if (way > 0) order.Reverse();
        // Toward the start of the list now, so the first of them goes first.
        for (var i = 1; i < order.Count; i++)
            if (ids.Contains(order[i].Id) && !ids.Contains(order[i - 1].Id))
                (order[i - 1], order[i]) = (order[i], order[i - 1]);
        if (way > 0) order.Reverse();
        return design with { Elements = order };
    }
}
