using Avalonia;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Arrangement;

/// <summary>Where a widget is on the sheet, and how large.</summary>
internal readonly record struct Place(double X, double Y, double Scale = 1, bool IsHidden = false);

/// <summary>A block on the page, which can be moved, resized, and hidden.</summary>
/// <param name="Home">Where it is until the user changes that.</param>
internal sealed record Piece(Block Block, Screen Screen, Place Home) {
    public string Id => Block.Id;
    public Size Size => Block.Size;
}

/// <summary>The places of all widgets. Only holds what the user changed, so a better default still reaches everyone
/// else.</summary>
internal sealed class DeskLayout(IReadOnlyDictionary<string, Place> saved) {
    public const double Margin = 40;
    public const double Step = 20;
    public const double ScaleStep = 0.05;

    /// <summary>Where a row of widgets begins and ends, above what the buttons do.</summary>
    public const double RowTop = 478, RowBottom = 664;

    private const double Smallest = 0.5;
    private const double Largest = 1.6;
    private const double SnapReach = 7;
    public static readonly Size Sheet = ViewSize.Sheet;

    // Also keeps places of widgets that this version does not know.
    private readonly Dictionary<string, Place> _changed = new(saved);

    public IReadOnlyDictionary<string, Place> Changed => _changed;

    public Place Of(Piece piece) {
        return !piece.Block.IsFixed && _changed.TryGetValue(piece.Id, out var place) ? Fit(piece, place) : piece.Home;
    }

    public Rect BoundsOf(Piece piece) {
        return BoundsAt(piece, Of(piece));
    }

    public void Put(Piece piece, Place place) {
        _changed[piece.Id] = Fit(piece, place);
    }

    public void Reset(Piece piece) {
        _changed.Remove(piece.Id);
    }

    public void ResetAll() {
        _changed.Clear();
    }

    public static Rect BoundsAt(Piece piece, Place place) {
        return new Rect(new Point(place.X, place.Y), piece.Size * place.Scale);
    }

    /// <summary>Keeps the middle of the widget on the sheet, so it can always be found and taken hold of
    /// again.</summary>
    private static Place Fit(Piece piece, Place place) {
        var scale = Math.Clamp(place.Scale, Smallest, Largest);
        var half = piece.Size * scale / 2;
        return new Place(
            Math.Clamp(place.X, -half.Width, Sheet.Width - half.Width),
            Math.Clamp(place.Y, -half.Height, Sheet.Height - half.Height),
            scale, place.IsHidden && piece.Block.CanHide
        );
    }

    /// <summary>Lines a moving widget up with the sheet and the others, where it nearly is already.</summary>
    /// <returns>Its new corner, and the lines it met.</returns>
    public static (Point Corner, double? Vertical, double? Horizontal) Snap(Rect moving, IReadOnlyList<Rect> others) {
        var (right, vertical) = Nearest(
            [moving.Left, moving.Center.X, moving.Right],
            [
                Margin, Sheet.Width / 2, Sheet.Width - Margin,
                .. others.SelectMany(o => new[] { o.Left, o.Center.X, o.Right })
            ]
        );
        var (down, horizontal) = Nearest(
            [moving.Top, moving.Center.Y, moving.Bottom],
            [Sheet.Height / 2, .. others.SelectMany(o => new[] { o.Top, o.Center.Y, o.Bottom })]
        );
        return (moving.TopLeft + new Vector(right, down), vertical, horizontal);
    }

    /// <summary>Where something new fits without covering anything: along the bottom beside the middle, then above
    /// that.</summary>
    /// <param name="taken">What is on the page, without the controller.</param>
    public static Point FreePlace(Size size, IReadOnlyList<Rect> taken) {
        const double gap = 10, lowest = 652, highest = 450;
        var (left, right) = (Margin, Sheet.Width - Margin - size.Width);
        for (var y = lowest - size.Height; y >= highest; y -= gap) {
            foreach (var x in new[] { left, left + size.Width + gap, right, right - size.Width - gap }) {
                var place = new Rect(new Point(x, y), size);
                if (!taken.Any(t => t.Inflate(gap - 1).Intersects(place))) return place.Position;
            }
        }

        return new Point((Sheet.Width - size.Width) / 2, (Sheet.Height - size.Height) / 2);
    }

    /// <summary>Places in a row at the bottom, in this order. They get smaller when there are too many.</summary>
    public static Place[] Row(IReadOnlyList<Size> sizes) {
        const double widest = 20;
        var (room, total) = (Sheet.Width - 2 * Margin, sizes.Sum(s => s.Width));
        var gap = sizes.Count < 2 ? 0 : Math.Clamp((room - total) / (sizes.Count - 1), widest / 2, widest);
        var scale = Math.Min(1, (room - gap * (sizes.Count - 1)) / total);
        var x = (Sheet.Width - total * scale - gap * (sizes.Count - 1)) / 2;
        var row = new Place[sizes.Count];
        for (var i = 0; i < row.Length; i++) {
            row[i] = new Place(x, RowBottom - sizes[i].Height * scale, scale);
            x += sizes[i].Width * scale + gap;
        }

        return row;
    }

    /// <summary>The place nearest to the wanted one that covers nothing, or null when there is none.</summary>
    public static Point? NearestFree(Rect wanted, IReadOnlyList<Rect> taken) {
        const double step = 10, edge = 10;
        if (IsFree(wanted)) return wanted.Position;
        (Point? best, var nearest) = (null, double.PositiveInfinity);
        for (var y = edge; y <= Sheet.Height - edge - wanted.Height; y += step) {
            for (var x = edge; x <= Sheet.Width - edge - wanted.Width; x += step) {
                Vector way = new Point(x, y) - wanted.Position;
                if (way.SquaredLength >= nearest || !IsFree(new Rect(new Point(x, y), wanted.Size))) continue;
                (best, nearest) = (new Point(x, y), way.SquaredLength);
            }
        }

        return best;

        bool IsFree(Rect place) => !taken.Any(t => t.Deflate(1).Intersects(place));
    }

    private static (double Offset, double? Line) Nearest(double[] edges, double[] lines) {
        var (offset, met) = (SnapReach, (double?) null);
        foreach (var edge in edges) {
            foreach (var line in lines) {
                if (Math.Abs(line - edge) >= Math.Abs(offset)) continue;
                (offset, met) = (line - edge, line);
            }
        }

        return met is null ? (0, null) : (offset, met);
    }
}
