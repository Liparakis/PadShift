using System.Globalization;
using Avalonia;
using Avalonia.Media;
using PadShift.Core.Input;
using PadShift.Core.Typing;

namespace PadShift.Lab.Overlay;

/// <summary>Draws the options of the keyboard in the place of its keys.</summary>
internal static class KeyboardOptionsLayer {
    private const double Half = 330, RowHeight = 54, Space = 64, Glyph = 26;

    private static string[] Styles => [
        Texts.Of("keyboard_options.key_by_key"), Texts.Of("keyboard_options.two_sticks"),
        Texts.Of("keyboard_options.radial")
    ];

    // In the order of KeyboardOptions.Tools.
    private static string[] Tools => [
        Texts.Of("keyboard_options.copy"), Texts.Of("keyboard_options.cut"), Texts.Of("keyboard_options.paste"),
        Texts.Of("keyboard_options.all"), Texts.Of("common.undo"),
        Texts.Of("keyboard_options.delete")
    ];

    /// <param name="center">Of the keyboard.</param>
    public static void Draw(
        DrawingContext context,
        KeyboardView view,
        Point center,
        ButtonSymbols symbols,
        ControlMap map
    ) {
        var rows = KeyboardOptions.RowsOf(view.Style);
        var middle = center - new Vector(0, rows.Count * Space / 2);
        foreach (var row in rows) {
            switch (row) {
                case KeyboardOption.Edit:
                    DrawChoices(context, Tools, view.Option == row ? view.Tool : null, middle);
                    break;
                case KeyboardOption.Style:
                    DrawChoices(context, Styles, (int) view.Style, middle);
                    break;
                case KeyboardOption.StickSpeed:
                    DrawScale(
                        context, Texts.Of("keyboard_options.stick_speed"), view.StickSpeed, KeyboardChoice.Slowest,
                        KeyboardChoice.Fastest, 1, "", middle
                    );
                    break;
                case KeyboardOption.Size:
                    DrawScale(
                        context, Texts.Of("keyboard_options.size"), view.Size, KeyboardChoice.Smallest,
                        KeyboardChoice.Largest, KeyboardChoice.PercentStep, "%", middle
                    );
                    break;
                default:
                    DrawScale(
                        context, Texts.Of("keyboard_options.opacity"), view.Opacity, KeyboardChoice.FaintestOpacity,
                        KeyboardChoice.FullOpacity, KeyboardChoice.PercentStep, "%", middle
                    );
                    break;
            }

            if (view.Option == row) {
                context.DrawRectangle(
                    null, OverlayPalette.Line(OverlayPalette.Accent, 2),
                    new Rect(middle.X - Half - 5, middle.Y - RowHeight / 2 - 3, 2 * Half + 10, RowHeight + 6), 18, 18
                );
            }

            middle += new Vector(0, Space);
        }

        (PadControl, string)[] hints = [
            (PadControl.RightStick, Texts.Of("keyboard_options.move")),
            (PadControl.RightStickClick, Texts.Of("keyboard_options.auto_place")),
            (PadControl.B, Texts.Of("common.done"))
        ];
        DrawHints(
            context, middle, symbols, map,
            view.Option == KeyboardOption.Edit ? [(PadControl.A, Tools[view.Tool]), .. hints] : hints
        );
    }

    private static void DrawChoices(DrawingContext context, string[] names, int? chosen, Point middle) {
        var width = 2 * Half / names.Length;
        for (var i = 0; i < names.Length; i++) {
            var box = new Rect(middle.X - Half + i * width, middle.Y - RowHeight / 2, width, RowHeight).Deflate(4);
            context.DrawRectangle(chosen == i ? OverlayPalette.Chosen : OverlayPalette.Key, null, box, 13, 13);
            KeyboardLayer.DrawText(
                context, names[i], 22, box.Center, chosen == i ? OverlayPalette.InkFill : OverlayPalette.Text,
                box.Width - 16
            );
        }
    }

    private static void DrawScale(
        DrawingContext context,
        string name,
        int value,
        int least,
        int most,
        int step,
        string unit,
        Point middle
    ) {
        const double left = -120, room = 340, gap = 7;
        var label = OverlayPalette.Fitted(name, 22, Half + left - 30);
        context.DrawText(label, new Point(middle.X - Half + 20, middle.Y - label.Height / 2));
        var count = (most - least) / step + 1;
        var width = room / count;
        for (var i = 0; i < count; i++) {
            context.DrawRectangle(
                least + i * step <= value ? OverlayPalette.Chosen : OverlayPalette.Key, null,
                new Rect(middle.X + left + i * width, middle.Y - 6, width - gap, 12), 6, 6
            );
        }

        KeyboardLayer.DrawText(
            context, value.ToString(CultureInfo.InvariantCulture) + unit, 23,
            middle + new Vector(Half - 48, 0), OverlayPalette.Text
        );
    }

    private static void DrawHints(
        DrawingContext context,
        Point middle,
        ButtonSymbols symbols,
        ControlMap map,
        (PadControl Control, string Text)[] hints
    ) {
        const double space = 36, gap = 10;
        var parts = hints.Select(h => (Control: map.ControlFor(h.Control),
            Label: OverlayPalette.Label(h.Text, 21, OverlayPalette.QuietText))
        ).ToList();
        var x = middle.X - (parts.Sum(p => ButtonGlyphs.Width(p.Control, Glyph) + gap + p.Label.Width) +
                            space * (parts.Count - 1)) / 2;
        foreach (var (control, label) in parts) {
            ButtonGlyphs.Draw(context, control, new Point(x, middle.Y - Glyph / 2), Glyph, symbols);
            x += ButtonGlyphs.Width(control, Glyph) + gap;
            context.DrawText(label, new Point(x, middle.Y - label.Height / 2));
            x += label.Width + space;
        }
    }
}
