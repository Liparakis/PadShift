using Avalonia;
using Avalonia.Media;
using PadShift.Core.Input;
using PadShift.Core.Typing;
using PadShift.Platform.Windows.Desktop;

namespace PadShift.Lab.Overlay;

/// <summary>Draws the groups of radial typing around the letters of the chosen one, which lie as their buttons do.</summary>
internal static class RadialKeyboardLayer {
    public const double Radius = 222;
    private const double GroupRadius = 57, Ring = Radius - GroupRadius;

    // In the order of RadialKeys.Buttons.
    private static readonly Vector[] Sides = [new(-1, 0), new(0, -1), new(1, 0), new(0, 1)];
    private static readonly PadControl[] Controls = [PadControl.X, PadControl.Y, PadControl.B, PadControl.A];

    public static void Draw(
        DrawingContext context,
        KeyboardView view,
        Point center,
        ButtonSymbols symbols,
        ControlMap map
    ) {
        for (var group = 0; group < EightWays.Count; group++) {
            var angle = group * 2 * Math.PI / EightWays.Count;
            var middle = center + new Vector(Math.Sin(angle), -Math.Cos(angle)) * Ring;
            var isChosen = view.Group == group;
            if (RadialKeys.At(group, 0, view.IsNumbers) is null) continue;
            context.DrawEllipse(
                isChosen ? OverlayPalette.Chosen : OverlayPalette.Key, null, middle, GroupRadius, GroupRadius
            );
            for (var place = 0; place < Sides.Length; place++) {
                if (LabelOf(view, group, place) is { } text) {
                    KeyboardLayer.DrawText(
                        context, text, 25, middle + Sides[place] * 31,
                        isChosen ? OverlayPalette.InkFill : OverlayPalette.Text
                    );
                }
            }
        }

        // The eyes can stay in the middle: the letters repeat there, next to the buttons that type them.
        if (view.Group is not { } chosen) return;
        for (var place = 0; place < Sides.Length; place++) {
            if (LabelOf(view, chosen, place) is not { } text) continue;
            const double glyph = 25;
            var control = map.ControlFor(Controls[place]);
            ButtonGlyphs.Draw(
                context, control,
                center + Sides[place] * 30 - new Vector(ButtonGlyphs.Width(control, glyph) / 2, glyph / 2), glyph,
                symbols
            );
            KeyboardLayer.DrawText(context, text, 34, center + Sides[place] * 72, OverlayPalette.Text);
        }
    }

    private static string? LabelOf(KeyboardView view, int group, int place) {
        return RadialKeys.At(group, place, view.IsNumbers, view.IsGreek) is { } code
            ? KeyLabels.Of(code, view.IsShifted)
            : null;
    }
}
