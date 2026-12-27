using System.Numerics;
using PadShift.Core.Scene;

namespace PadShift.Core.Navigation;

/// <summary>
///     Finds places where a double-click can only pick a word: it cannot open a file, press a button, or maximize a
///     window.
/// </summary>
internal static class PlainSpot {
    /// <param name="barHeight">How much of a window counts as its title bar, in pixels.</param>
    /// <returns>False as well when it is not known what is there.</returns>
    public static bool IsAt(SceneSnapshot scene, Vector2 point, double barHeight) {
        return scene.WindowAt(point) is { IsRead: true, IsSuspect: false, Targets.Length: > 0 } window
               && !(window.HasTitleBar && point.Y < window.Bounds.Top + barHeight)
               && !window.Targets.Any(t => t.Bounds.Contains(point));
    }
}
