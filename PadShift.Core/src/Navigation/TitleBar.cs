using System.Numerics;
using PadShift.Core.Geometry;
using PadShift.Core.Scene;

namespace PadShift.Core.Navigation;

/// <summary>Finds the free part of a window's title bar, which is where the window can be held and moved.</summary>
/// <remarks>Apps do not report it as an element, so it is worked out from the window and the elements on it.</remarks>
public static class TitleBar {
    private const string Prefix = "titlebar:";

    // A smaller gap lies between two buttons and is not a place to hold the window.
    private const int NarrowestPart = 24;

    /// <summary>True for the stand-in that <see cref="At" /> returns. It is shown, but nothing jumps to it or is drawn to it.</summary>
    public static bool Is(Target? target) {
        return target?.Id.StartsWith(Prefix, StringComparison.Ordinal) == true;
    }

    /// <param name="targets">The elements that may lie on the title bar.</param>
    /// <param name="height">How much of the window counts as its title bar, in pixels.</param>
    /// <param name="last">What was found before. The same part gives the same answer again.</param>
    /// <returns>The free part around the point, or null when the point is not on one.</returns>
    public static Target? At(
        SceneWindow window,
        List<Target> targets,
        Vector2 point,
        double height,
        Target? last = null
    ) {
        var bounds = window.Bounds;
        var bar = new PixelRect(
            bounds.Left, bounds.Top, bounds.Right, Math.Min(bounds.Bottom, bounds.Top + (int) height)
        );
        if (!window.HasTitleBar || !bar.Contains(point)) return null;

        // Some title bars are shorter. What begins in the lower half and goes on below is the app's content.
        foreach (var target in targets) {
            var box = target.Visible;
            if (box.Top > bar.Top + bar.Height / 2 && box.Top < bar.Bottom && box.Bottom > bar.Bottom)
                bar = bar with { Bottom = box.Top };
        }

        if (!bar.Contains(point)) return null;
        var (left, right) = (bar.Left, bar.Right);
        foreach (var target in targets) {
            var box = target.Visible;
            if (box.Intersect(bar).IsEmpty) continue;
            if (box.Right <= point.X) left = Math.Max(left, box.Right);
            else if (box.Left > point.X) right = Math.Min(right, box.Left);
            // Above or below a button, not beside it.
            else return null;
        }

        var part = new PixelRect(left, bar.Top, right, bar.Bottom);
        if (last is not null && last.WindowId == window.Id && last.Visible == part && Is(last)) return last;
        return part.Width < NarrowestPart
            ? null
            : new Target($"{Prefix}{window.Id}:{left}", window.Id, part, part, "Title bar", "");
    }
}
