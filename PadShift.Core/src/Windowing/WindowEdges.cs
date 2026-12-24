using System.Numerics;
using PadShift.Core.Geometry;

namespace PadShift.Core.Windowing;

[Flags]
public enum WindowEdges
{
    None = 0,
    Left = 1,
    Top = 2,
    Right = 4,
    Bottom = 8,
}

public static class WindowEdgeGeometry
{
    public const int MinimumWidth = 240;
    public const int MinimumHeight = 140;

    /// <summary>Picks an edge or corner from a direction. Each of the eight gets an equal 45 degree share.</summary>
    public static WindowEdges FromDirection(Vector2 direction)
    {
        // sin(22.5 degrees): past this on both axes means a corner.
        const float corner = 0.3827f;
        var unit = Vector2.Normalize(direction);
        var edges = WindowEdges.None;
        if (unit.X <= -corner) edges |= WindowEdges.Left;
        if (unit.X >= corner) edges |= WindowEdges.Right;
        if (unit.Y <= -corner) edges |= WindowEdges.Top;
        if (unit.Y >= corner) edges |= WindowEdges.Bottom;
        return edges;
    }

    /// <summary>Moves the chosen edges. Stops at the minimum size and never pushes the opposite edge.</summary>
    public static PixelRect Resize(PixelRect bounds, WindowEdges edges, int dx, int dy)
    {
        var (left, top, right, bottom) = bounds;
        if (edges.HasFlag(WindowEdges.Left)) left = Math.Min(left + dx, right - MinimumWidth);
        if (edges.HasFlag(WindowEdges.Right)) right = Math.Max(right + dx, left + MinimumWidth);
        if (edges.HasFlag(WindowEdges.Top)) top = Math.Min(top + dy, bottom - MinimumHeight);
        if (edges.HasFlag(WindowEdges.Bottom)) bottom = Math.Max(bottom + dy, top + MinimumHeight);
        return new PixelRect(left, top, right, bottom);
    }
}
