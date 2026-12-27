using System.Numerics;
using PadShift.Core.Geometry;

namespace PadShift.Core.Windowing;

/// <summary>
///     The places a window can snap to: a half or quarter of the work area, or all of it. A zone is named
///     by the edges it touches, so <see cref="WindowEdges.Left" /> is the left half. <see cref="WindowEdges.Top" />
///     alone means maximized.
/// </summary>
/// <remarks>
///     PadShift places windows itself. The Windows shortcut for snapping opens a window picker that takes
///     the focus, so a second press would no longer reach the window.
/// </remarks>
public static class WindowSnap {
    private const WindowEdges Sides = WindowEdges.Left | WindowEdges.Right;
    private const int Tolerance = 4;

    private static readonly WindowEdges[] Zones = [
        WindowEdges.Left, WindowEdges.Left | WindowEdges.Top, WindowEdges.Left | WindowEdges.Bottom,
        WindowEdges.Right, WindowEdges.Right | WindowEdges.Top, WindowEdges.Right | WindowEdges.Bottom
    ];

    public static PixelRect Area(PixelRect work, WindowEdges zone) {
        if (zone == WindowEdges.Top) return work;
        var (middleX, middleY) = ((work.Left + work.Right) / 2, (work.Top + work.Bottom) / 2);
        return new PixelRect(
            zone.HasFlag(WindowEdges.Right) ? middleX : work.Left,
            zone.HasFlag(WindowEdges.Bottom) ? middleY : work.Top,
            zone.HasFlag(WindowEdges.Left) ? middleX : work.Right,
            zone.HasFlag(WindowEdges.Top) ? middleY : work.Bottom
        );
    }

    /// <summary>The zone the window is in now, or None.</summary>
    public static WindowEdges ZoneOf(PixelRect work, PixelRect bounds) {
        return Zones.FirstOrDefault(zone => Area(work, zone).IsNear(bounds, Tolerance));
    }

    /// <summary>Where one press leads. None means nowhere.</summary>
    public static WindowEdges Next(WindowEdges current, WindowEdges press) {
        if ((press & Sides) != 0) return press | (current & ~Sides);
        var side = current & Sides;
        if (side == WindowEdges.None) return press == WindowEdges.Top ? WindowEdges.Top : WindowEdges.None;
        var opposite = press == WindowEdges.Top ? WindowEdges.Bottom : WindowEdges.Top;
        if (current.HasFlag(opposite)) return side;

        // Up from a top quarter maximizes. Down from a bottom quarter stays there.
        return current.HasFlag(press) && press == WindowEdges.Top ? WindowEdges.Top : side | press;
    }

    /// <summary>
    ///     The zone a dragged window will snap to: the edges it was pushed past or that
    ///     <paramref name="held" />, the point where it is held, has reached. None when there are none.
    /// </summary>
    public static WindowEdges ForDrag(PixelRect work, PixelRect bounds, Vector2 held, double distance) {
        var left = work.Left - bounds.Left >= distance || held.X <= work.Left;
        var right = bounds.Right - work.Right >= distance || held.X >= work.Right - 1;
        var above = work.Top - bounds.Top >= distance || held.Y <= work.Top;
        if (left == right) return above && !left ? WindowEdges.Top : WindowEdges.None;
        return (left ? WindowEdges.Left : WindowEdges.Right) |
               (above ? WindowEdges.Top :
                   bounds.Bottom - work.Bottom >= distance ? WindowEdges.Bottom : WindowEdges.None);
    }
}
