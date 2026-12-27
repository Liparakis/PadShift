using System.Numerics;

namespace PadShift.Core.Geometry;

/// <summary>A rectangle in physical screen pixels. Right and Bottom are exclusive.</summary>
public readonly record struct PixelRect(int Left, int Top, int Right, int Bottom) {
    public int Width => Right - Left;
    public int Height => Bottom - Top;
    public bool IsEmpty => Right <= Left || Bottom <= Top;
    public long Area => IsEmpty ? 0 : (long) Width * Height;
    public Vector2 Center => new((Left + Right) / 2f, (Top + Bottom) / 2f);

    public bool Contains(Vector2 p) {
        return p.X >= Left && p.X < Right && p.Y >= Top && p.Y < Bottom;
    }

    public PixelRect Offset(int dx, int dy) {
        return new PixelRect(Left + dx, Top + dy, Right + dx, Bottom + dy);
    }

    public PixelRect Intersect(PixelRect other) {
        return new PixelRect(
            Math.Max(Left, other.Left), Math.Max(Top, other.Top),
            Math.Min(Right, other.Right), Math.Min(Bottom, other.Bottom)
        );
    }

    /// <summary>Closest point inside the rectangle, which is the point itself when already inside.</summary>
    public Vector2 Clamp(Vector2 p) {
        return new Vector2(
            Math.Clamp(p.X, Left, Math.Max(Left, Right - 1)),
            Math.Clamp(p.Y, Top, Math.Max(Top, Bottom - 1))
        );
    }

    public bool IsNear(PixelRect other, int tolerance) {
        return Math.Abs(Left - other.Left) <= tolerance && Math.Abs(Top - other.Top) <= tolerance &&
               Math.Abs(Right - other.Right) <= tolerance && Math.Abs(Bottom - other.Bottom) <= tolerance;
    }

    /// <summary>Adds the parts of this rectangle that <paramref name="cover" /> does not hide.</summary>
    public void SubtractInto(PixelRect cover, ICollection<PixelRect> output) {
        var hidden = Intersect(cover);
        if (hidden.IsEmpty) {
            output.Add(this);
            return;
        }

        if (hidden.Top > Top) output.Add(this with { Bottom = hidden.Top });
        if (hidden.Bottom < Bottom) output.Add(this with { Top = hidden.Bottom });
        if (hidden.Left > Left) output.Add(new PixelRect(Left, hidden.Top, hidden.Left, hidden.Bottom));
        if (hidden.Right < Right) output.Add(new PixelRect(hidden.Right, hidden.Top, Right, hidden.Bottom));
    }
}
