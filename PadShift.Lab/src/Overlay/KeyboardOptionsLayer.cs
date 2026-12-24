using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using PadShift.Core.Input;
using PadShift.Core.Typing;

namespace PadShift.Lab.Overlay;

/// <summary>Draws the options of the keyboard in the place of its keys.</summary>
internal static class KeyboardOptionsLayer
{
    private const double Half = 300, RowHeight = 62, Glyph = 26;
    private static readonly IBrush Fill = new ImmutableSolidColorBrush(Color.FromRgb(44, 44, 50));
    private static readonly string[] Styles = ["Key by key", "Two sticks", "Radial"];

    /// <param name="center">Of the keyboard.</param>
    public static void Draw(DrawingContext context, KeyboardView view, Point center, ButtonSymbols symbols, ControlMap map)
    {
        var hasSpeed = view.Style == KeyboardStyle.TwoSticks;
        var styles = center - new Vector(0, hasSpeed ? 82 : 50);
        const double width = 2 * Half / 3;
        for (var i = 0; i < Styles.Length; i++)
        {
            var box = new Rect(styles.X - Half + i * width, styles.Y - RowHeight / 2, width, RowHeight).Deflate(5);
            var isChosen = (int)view.Style == i;
            context.DrawRectangle(isChosen ? Brushes.White : Fill, null, box, 14, 14);
            KeyboardLayer.DrawText(context, Styles[i], 23, box.Center, isChosen ? OverlayPalette.InkFill : OverlayPalette.Text);
        }

        if (hasSpeed) DrawSpeed(context, view.StickSpeed, styles + new Vector(0, 82));
        var row = view.Option == KeyboardOption.StickSpeed && hasSpeed ? styles + new Vector(0, 82) : styles;
        context.DrawRectangle(null, OverlayPalette.Line(OverlayPalette.Light, 2), new Rect(row.X - Half - 6, row.Y - RowHeight / 2 - 6, 2 * Half + 12, RowHeight + 12), 20, 20);

        DrawHints(context, new Point(center.X, styles.Y + (hasSpeed ? 170 : 96)), symbols, map,
            [(PadControl.RightStick, "Move"), (PadControl.RightStickClick, "Auto place"), (PadControl.B, "Done")]);
    }

    private static void DrawSpeed(DrawingContext context, int speed, Point middle)
    {
        var name = OverlayPalette.Label("Stick speed", 23, OverlayPalette.Text);
        context.DrawText(name, new Point(middle.X - Half + 20, middle.Y - name.Height / 2));
        for (var i = KeyboardChoice.Slowest; i <= KeyboardChoice.Fastest; i++)
        {
            var bar = new Rect(middle.X - 90 + (i - 1) * 34, middle.Y - 6, 26, 12);
            context.DrawRectangle(i <= speed ? Brushes.White : Fill, null, bar, 6, 6);
        }

        KeyboardLayer.DrawText(context, speed.ToString(System.Globalization.CultureInfo.InvariantCulture), 25, middle + new Vector(Half - 40, 0), OverlayPalette.Text);
    }

    private static void DrawHints(DrawingContext context, Point middle, ButtonSymbols symbols, ControlMap map, (PadControl Control, string Text)[] hints)
    {
        const double space = 36, gap = 10;
        var parts = hints.Select(h => (Control: map.ControlFor(h.Control), Label: OverlayPalette.Label(h.Text, 21, OverlayPalette.QuietText))).ToList();
        var x = middle.X - (parts.Sum(p => ButtonGlyphs.Width(p.Control, Glyph) + gap + p.Label.Width) + space * (parts.Count - 1)) / 2;
        foreach (var (control, label) in parts)
        {
            ButtonGlyphs.Draw(context, control, new Point(x, middle.Y - Glyph / 2), Glyph, symbols);
            x += ButtonGlyphs.Width(control, Glyph) + gap;
            context.DrawText(label, new Point(x, middle.Y - label.Height / 2));
            x += label.Width + space;
        }
    }
}
