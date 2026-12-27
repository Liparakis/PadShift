using Avalonia;
using Avalonia.VisualTree;

namespace PadShift.Lab.Shell;

/// <summary>Chooses what a direction leads to in PadShift's own window, from the layout alone.</summary>
internal static class FocusNavigator {
    private const double AcrossWeight = 0.42;

    // Leaving the current row or column costs more than going further along it.
    private const double GapWeight = 2.7;

    /// <returns>One of <paramref name="buttons"/>, or null when nothing lies in that direction.</returns>
    public static ActionButton? Next(
        IReadOnlyList<ActionButton> buttons,
        Visual window,
        int from,
        int right,
        int down
    ) {
        var boxes = buttons.Select(b =>
                               b.TransformToVisual(window) is { } place
                                   ? new Rect(b.Bounds.Size).TransformToAABB(place)
                                   : default
                           )
                           .ToList();
        return Next(boxes, from, right, down) is { } next ? buttons[next] : null;
    }

    /// <summary>The button at a point of the window, from the layout. A hit test still sees the last frame.</summary>
    public static ActionButton? At(Point point, Visual window, Visual within) => within
        .GetVisualDescendants().OfType<ActionButton>().FirstOrDefault(b =>
            window.TranslatePoint(point, b) is { } inside && new Rect(b.Bounds.Size).Contains(inside)
        );

    /// <returns>An index into <paramref name="boxes"/>, or null when nothing lies in that direction.</returns>
    public static int? Next(IReadOnlyList<Rect> boxes, int from, int right, int down) {
        var start = boxes[from];
        int? best = null;
        var lowest = double.PositiveInfinity;
        for (var i = 0; i < boxes.Count; i++) {
            var box = boxes[i];
            var way = box.Center - start.Center;
            var along = way.X * right + way.Y * down;
            if (i == from || along < 3) continue;
            var across = Math.Abs(way.X * down + way.Y * right);
            var gap = right != 0
                ? Math.Max(0, Math.Max(start.Top - box.Bottom, box.Top - start.Bottom))
                : Math.Max(0, Math.Max(start.Left - box.Right, box.Left - start.Right));
            var cost = along + across * AcrossWeight + gap * GapWeight;
            if (cost >= lowest) continue;
            (best, lowest) = (i, cost);
        }

        return best;
    }
}
