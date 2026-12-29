using Avalonia;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Studio;

/// <summary>
///     Lays a page out in the room there is, see <see cref="Design.Adapts" />. Each piece keeps its distance to the
///     edge
///     it belongs to, or to the middle, and those with <see cref="Element.Grows" /> take what is left.
/// </summary>
internal static class Adapting {
    /// <summary>Below this a page counts as narrow or short, see <see cref="LiveValue.States" />.</summary>
    public const double Narrow = 960, Short = 560;

    private const double Smallest = 20, Margin = 16;

    // Text above this size is a headline, and this much of it is always left.
    private const double Headline = 24, LeastHeadline = 0.65;

    /// <summary>Whether a state is about the room, and whether it is so there. Null for any other state.</summary>
    public static bool? IsSo(string? state, Size room) {
        return state switch {
            "Narrow" => room.Width < Narrow, "Short" => room.Height < Short,
            "!Narrow" => room.Width >= Narrow, "!Short" => room.Height >= Short, _ => null
        };
    }

    /// <summary>The page in that room. What is only there in another room is left out.</summary>
    public static Design Of(Design design, Size room, ViewSize view) {
        var (wider, higher) = (room.Width - design.Width, room.Height - design.Height);
        return design with {
            Width = room.Width, Height = room.Height, Elements = [
                .. design.Elements.Where(e => IsSo(e.Shown, room) != false).Select(e => e.Fills
                    ? e with { X = 0, Y = 0, Width = room.Width, Height = room.Height, Shown = Rest(e.Shown) }
                    : Place(Sized(e, room, view), wider, higher) with { Shown = Rest(e.Shown) }
                )
            ]
        };

        string? Rest(string? state) => IsSo(state, room) is null ? state : null;
    }

    // Text grows with the wish of the user, away from the edge it belongs to. A headline gets smaller in a low window,
    // and no line is wider than the page.
    private static Element Sized(Element piece, Size room, ViewSize view) {
        if (piece.Kind is not (ElementKind.Text or ElementKind.Ways or ElementKind.Hints)) return piece;
        var most = Math.Max(Smallest, room.Width - 2 * Margin);
        if (piece.Width > most && piece.Grows is not (Growth.Wide or Growth.Both))
            piece = piece with { X = piece.X + (piece.Width - most) / 2, Width = most };
        var factor = view.TextFactor * (piece.Size > Headline ? Math.Clamp(room.Height / Short, LeastHeadline, 1) : 1);
        if (factor == 1) return piece;
        var added = piece.Height * (factor - 1);
        return piece with {
            Size = Math.Clamp((int) Math.Round(piece.Size * factor), 4, 400), Height = piece.Height + added,
            Y = piece.Y - (IsLow(piece.Edge) ? added : IsHigh(piece.Edge) ? 0 : added / 2)
        };
    }

    private static Element Place(Element piece, double wider, double higher) {
        var (growsWide, growsHigh) = (
            piece.Grows is Growth.Wide or Growth.Both, piece.Grows is Growth.High or Growth.Both
        );
        return piece with {
            X = piece.X + (growsWide || piece.Edge is Edge.Left or Edge.TopLeft or Edge.BottomLeft ? 0
                : piece.Edge is Edge.Right or Edge.TopRight or Edge.BottomRight ? wider : wider / 2),
            Y = piece.Y + (growsHigh || IsHigh(piece.Edge) ? 0 : IsLow(piece.Edge) ? higher : higher / 2),
            Width = growsWide ? Math.Max(Smallest, piece.Width + wider) : piece.Width,
            Height = growsHigh ? Math.Max(Smallest, piece.Height + higher) : piece.Height
        };
    }

    private static bool IsHigh(Edge edge) {
        return edge is Edge.Top or Edge.TopLeft or Edge.TopRight;
    }

    private static bool IsLow(Edge edge) {
        return edge is Edge.Bottom or Edge.BottomLeft or Edge.BottomRight;
    }
}
