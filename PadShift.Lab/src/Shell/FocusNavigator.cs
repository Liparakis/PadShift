using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace PadShift.Lab.Shell;

/// <summary>Chooses what a direction leads to in PadShift's own window, from the layout alone.</summary>
internal static class FocusNavigator {
    private const double AcrossWeight = 0.42;

    // Leaving the current row or column costs more than going further along it.
    private const double GapWeight = 2.7;

    // How far apart the middles of two on the same line can be, and more than any window is wide.
    private const double SameLine = 3, OffLine = 100_000;

    // A line of a list is at least this many times as wide as it is high. No button of a controller is.
    private const double RowShape = 6;

    /// <returns>One of <paramref name="buttons"/>, or null when nothing lies in that direction.</returns>
    public static ActionButton? Next(
        IReadOnlyList<ActionButton> buttons,
        Visual window,
        int from,
        int right,
        int down
    ) {
        // Up and down stay in a list as long as it goes on. The rows that are scrolled away lie behind something else.
        var lists = down == 0 ? [] : buttons[from].GetVisualAncestors().OfType<ScrollViewer>();
        foreach (var list in lists) {
            var inside = buttons.Where(b => list.IsVisualAncestorOf(b)).ToList();
            if (Nearest(inside, window, inside.IndexOf(buttons[from]), right, down) is { } near) return near;
        }

        return Nearest(buttons, window, from, right, down);
    }

    private static ActionButton? Nearest(
        IReadOnlyList<ActionButton> buttons, Visual window, int from, int right, int down
    ) {
        var boxes = buttons.Select(b =>
                               b.TransformToVisual(window) is { } place
                                   ? new Rect(b.Bounds.Size).TransformToAABB(place)
                                   : default
                           )
                           .ToList();
        return Next(boxes, from, right, down) is { } next ? buttons[next] : null;
    }

    /// <summary>Whether nothing hides it. A window that waits in the tray does not count, unlike with Avalonia's own
    /// property.</summary>
    public static bool IsShown(Visual visual, Visual window) {
        return visual.GetSelfAndVisualAncestors().TakeWhile(v => v != window).All(v => v.IsVisible);
    }

    /// <summary>Scrolls to a button. In a long list the one after it shows too, and the title above the first.</summary>
    public static void Reveal(ActionButton button) {
        if (button.FindAncestorOfType<ScrollViewer>() is { } list &&
            list.GetVisualDescendants().OfType<ActionButton>().FirstOrDefault() == button) list.ScrollToHome();
        else button.BringIntoView(new Rect(button.Bounds.Size).Inflate(new Thickness(0, 26)));
    }

    /// <summary>The button at a point of the window, from the layout. A hit test still sees the last frame.</summary>
    public static ActionButton? At(Point point, Visual window, Visual within) => within
        .GetVisualDescendants().OfType<ActionButton>().FirstOrDefault(b =>
            window.TranslatePoint(point, b) is { } inside && new Rect(b.Bounds.Size).Contains(inside)
        );

    /// <returns>An index into <paramref name="boxes"/>, or null when nothing lies in that direction.</returns>
    public static int? Next(IReadOnlyList<Rect> boxes, int from, int right, int down) {
        var start = boxes[from];
        var isRow = start.Width > start.Height * RowShape;
        int? best = null;
        var lowest = double.PositiveInfinity;
        for (var i = 0; i < boxes.Count; i++) {
            var box = boxes[i];
            var way = box.Center - start.Center;
            var along = way.X * right + way.Y * down;
            // What lies above a wide row is not beside it, however far its middle is to one side.
            if (i == from || along < (right != 0 && isRow ? start.Width / 2 : 3)) continue;
            var across = Math.Abs(way.X * down + way.Y * right);
            var gap = right != 0
                ? Math.Max(0, Math.Max(start.Top - box.Bottom, box.Top - start.Bottom))
                : Math.Max(0, Math.Max(start.Left - box.Right, box.Left - start.Right));
            var cost = along + across * AcrossWeight + gap * GapWeight;
            // To the side, what is on the same line always comes before anything above or below it.
            if (right != 0 && (across > SameLine || box.Height > start.Height * 1.5)) cost += OffLine;
            if (cost >= lowest) continue;
            (best, lowest) = (i, cost);
        }

        return best;
    }
}
