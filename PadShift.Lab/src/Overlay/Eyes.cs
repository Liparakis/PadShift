using Avalonia;
using Avalonia.Media;

namespace PadShift.Lab.Overlay;

/// <summary>
///     PadShift's two dots. Open while it is ready, and closed while it is
///     stopped or not sure of a target.
/// </summary>
internal static class Eyes {
    private const double Gap = 9;

    /// <param name="isTinted">Shows open eyes in the accent color, as a sign of being on.</param>
    public static void Draw(DrawingContext context, Point center, double unit, bool open, bool isTinted = false) {
        for (var side = -1; side <= 1; side += 2) {
            var eye = center + new Vector(side * Gap * unit, 0);
            if (open) {
                context.DrawEllipse(
                    isTinted ? OverlayPalette.Chosen : Brushes.White, null, eye, 2.4 * unit, 2.4 * unit
                );
            } else {
                context.DrawLine(
                    OverlayPalette.Line(OverlayPalette.Light, 2 * unit), eye - new Vector(3.5 * unit, 0),
                    eye + new Vector(3.5 * unit, 0)
                );
            }
        }
    }
}
