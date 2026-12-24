using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PixelRect = PadShift.Core.Geometry.PixelRect;

namespace PadShift.Lab.Overlay;

/// <summary>Draws the quick menu as a wheel: a slice lies exactly where the stick points, and the middle says what happens next.</summary>
internal static class QuickMenuLayer
{
    private const double Outer = 330, Inner = 142, Gap = 8, IconSize = 46, TextSize = 21, Pushed = 14;
    private static readonly IBrush Veil = new ImmutableSolidColorBrush(Color.FromArgb(150, 0, 0, 0));
    private static readonly IBrush EmptyFill = new ImmutableSolidColorBrush(Color.FromArgb(120, 16, 16, 20));
    private static readonly IPen Edge = OverlayPalette.Line(Color.FromArgb(60, 255, 255, 255), 1.2);
    private static readonly Geometry[] Slices = [.. Enumerable.Range(0, QuickMenuLayout.Places).Select(Slice)];

    /// <param name="nameOf">The name of an action, by its ID.</param>
    public static void Draw(
        DrawingContext context, QuickMenuView view, Func<string, string> nameOf, PixelRect display, double unit, ButtonSymbols symbols, ControlMap map)
    {
        context.DrawRectangle(Veil, null, new Rect(display.Left, display.Top, display.Width, display.Height));

        // A narrow display, such as one standing upright, gets a smaller menu.
        var scale = Math.Min(unit, display.Width * 0.94 / (2 * (Outer + Pushed)));
        var (x, y) = ((display.Left + display.Right) / 2.0, display.Top + display.Height * 0.48);
        using var _ = context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(x, y));
        for (var place = 0; place < QuickMenuLayout.Places; place++) DrawSlice(context, view, place, nameOf);
        context.DrawEllipse(OverlayPalette.Shade, Edge, default, Inner - Gap, Inner - Gap);
        if (view.Chosen is { } chosen && view.Layout.Actions[chosen] is { } choice) DrawChoice(context, nameOf(choice), choice, view.StaysOpen, symbols, map);
        else DrawHint(context, -17, "Point", map.ControlFor(PadControl.LeftStick), symbols, 27, OverlayPalette.Text);

        // How to get out without doing anything.
        if (view.StaysOpen) DrawHint(context, Outer + 50, "Close", map.ControlFor(PadControl.B), symbols, 23, OverlayPalette.QuietText);
        else if (view.Chosen is null) DrawLine(context, 24, "or let go to close", 19, OverlayPalette.QuietText);
        else DrawLine(context, Outer + 50, "Back to the middle to cancel", 21, OverlayPalette.QuietText);
    }

    private static void DrawSlice(DrawingContext context, QuickMenuView view, int place, Func<string, string> nameOf)
    {
        var angle = place * 2 * Math.PI / QuickMenuLayout.Places;
        var way = new Vector(Math.Sin(angle), -Math.Cos(angle));
        var isChosen = view.Chosen == place;
        using var _ = context.PushTransform(Matrix.CreateTranslation(isChosen ? way * Pushed : default));
        if (view.Layout.Actions[place] is not { } action)
        {
            context.DrawGeometry(EmptyFill, null, Slices[place]);
            return;
        }

        context.DrawGeometry(isChosen ? Brushes.White : OverlayPalette.Shade, isChosen ? OverlayPalette.Outline(0) : Edge, Slices[place]);
        var ink = isChosen ? OverlayPalette.Ink : OverlayPalette.Light;
        var text = OverlayPalette.Label(nameOf(action), TextSize, isChosen ? OverlayPalette.InkFill : null);
        (text.MaxTextWidth, text.MaxLineCount, text.TextAlignment, text.Trimming) = (138, 2, TextAlignment.Center, TextTrimming.CharacterEllipsis);
        var middle = (Point)(way * ((Outer + Inner) / 2 + 4));
        var top = middle.Y - (IconSize + 6 + text.Height) / 2;
        const double scale = IconSize / 24;
        using (context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(middle.X - IconSize / 2, top)))
        {
            context.DrawGeometry(null, OverlayPalette.Line(ink, 1.5), ActionIcons.Shape(action));
        }

        context.DrawText(text, new Point(middle.X - text.MaxTextWidth / 2, top + IconSize + 6));
    }

    private static void DrawChoice(DrawingContext context, string name, string action, bool staysOpen, ButtonSymbols symbols, ControlMap map)
    {
        var text = OverlayPalette.Label(name, 29);
        (text.MaxTextWidth, text.MaxLineCount, text.TextAlignment, text.Trimming) = (2 * Inner - 74, 2, TextAlignment.Center, TextTrimming.CharacterEllipsis);
        context.DrawText(text, new Point(-text.MaxTextWidth / 2, -14 - text.Height / 2));
        var below = text.Height / 2 + 16;
        if (staysOpen) DrawHint(context, below, "Run", map.ControlFor(PadControl.A), symbols, 20, OverlayPalette.QuietText);
        else DrawLine(context, below, BuiltInActions.Find(action)?.Repeats == true ? "Hold for more" : "Let go to run", 20, OverlayPalette.QuietText);
    }

    private static void DrawLine(DrawingContext context, double y, string text, double size, IBrush brush)
    {
        var label = OverlayPalette.Label(text, size, brush);
        context.DrawText(label, new Point(-label.Width / 2, y - label.Height / 2));
    }

    private static void DrawHint(DrawingContext context, double y, string text, PadControl control, ButtonSymbols symbols, double size, IBrush brush)
    {
        var label = OverlayPalette.Label(text, size, brush);
        var (glyph, gap) = (size * 1.3, size * 0.45);
        var x = -(ButtonGlyphs.Width(control, glyph) + gap + label.Width) / 2;
        ButtonGlyphs.Draw(context, control, new Point(x, y - glyph / 2), glyph, symbols);
        context.DrawText(label, new Point(x + ButtonGlyphs.Width(control, glyph) + gap, y - label.Height / 2));
    }

    // The gap is as wide at the inner edge as at the outer one.
    private static Geometry Slice(int place)
    {
        var (middle, half) = (place * 2 * Math.PI / QuickMenuLayout.Places, Math.PI / QuickMenuLayout.Places);
        var slice = new StreamGeometry();
        using var path = slice.Open();
        path.BeginFigure(At(Inner, -1), true);
        path.LineTo(At(Outer, -1));
        path.ArcTo(At(Outer, 1), new Size(Outer, Outer), 0, false, SweepDirection.Clockwise);
        path.LineTo(At(Inner, 1));
        path.ArcTo(At(Inner, -1), new Size(Inner, Inner), 0, false, SweepDirection.CounterClockwise);
        path.EndFigure(true);
        return slice;

        Point At(double radius, int side)
        {
            var angle = middle + side * (half - Math.Asin(Gap / 2 / radius));
            return new Point(Math.Sin(angle) * radius, -Math.Cos(angle) * radius);
        }
    }
}
