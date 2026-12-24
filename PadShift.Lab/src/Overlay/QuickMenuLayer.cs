using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PixelRect = PadShift.Core.Geometry.PixelRect;

namespace PadShift.Lab.Overlay;

/// <summary>Draws the quick menu: one pill in each direction, and the name of the choice in the middle.</summary>
internal static class QuickMenuLayer
{
    private const double RadiusX = 400, RadiusY = 270, PillHeight = 66, PillPadding = 28, TextSize = 25;
    private static readonly IBrush Veil = new ImmutableSolidColorBrush(Color.FromArgb(150, 0, 0, 0));
    private static readonly IPen Ring = OverlayPalette.Line(Color.FromArgb(70, 255, 255, 255), 1.5);

    /// <param name="nameOf">The name of an action, by its ID.</param>
    public static void Draw(
        DrawingContext context, QuickMenuView view, Func<string, string> nameOf, PixelRect display, double unit, ButtonSymbols symbols, ControlMap map)
    {
        context.DrawRectangle(Veil, null, new Rect(display.Left, display.Top, display.Width, display.Height));

        // A narrow display, such as one standing upright, gets a smaller menu.
        var scale = Math.Min(unit, display.Width * 0.94 / (2 * RadiusX + 300));
        var (x, y) = ((display.Left + display.Right) / 2.0, display.Top + display.Height * 0.47);
        using var _ = context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(x, y));
        context.DrawEllipse(GuideLayer.Dim, null, default, RadiusX * 1.6, RadiusY * 1.7);
        context.DrawEllipse(null, Ring, default, RadiusX * 0.62, RadiusY * 0.62);
        for (var place = 0; place < QuickMenuLayout.Places; place++)
        {
            var angle = place * 2 * Math.PI / QuickMenuLayout.Places;
            var way = new Vector(Math.Sin(angle), -Math.Cos(angle));
            var mark = new Point(way.X * RadiusX * 0.62, way.Y * RadiusY * 0.62);
            var isChosen = view.Chosen == place;

            // The mark on the ring shows the choice by its size as well, close to where the eyes rest.
            context.DrawEllipse(isChosen ? Brushes.White : OverlayPalette.QuietText, null, mark, isChosen ? 9 : 2.5, isChosen ? 9 : 2.5);
            if (view.Layout.Actions[place] is { } action) DrawPill(context, nameOf(action), new Point(way.X * RadiusX, way.Y * RadiusY), isChosen);
        }

        if (view.Chosen is { } chosen && view.Layout.Actions[chosen] is { } choice)
        {
            var name = OverlayPalette.Label(nameOf(choice), 44);
            name.MaxTextWidth = RadiusX;
            name.TextAlignment = TextAlignment.Center;
            context.DrawText(name, new Point(-RadiusX / 2, -name.Height / 2));
        }
        else Eyes.Draw(context, default, 2.4, true);

        if (view.StaysOpen) DrawKeys(context, symbols, map);
    }

    private static void DrawPill(DrawingContext context, string name, Point middle, bool isChosen)
    {
        var text = OverlayPalette.Label(name, TextSize, isChosen ? OverlayPalette.InkFill : null);
        var box = new Rect(middle.X - text.Width / 2 - PillPadding, middle.Y - PillHeight / 2, text.Width + 2 * PillPadding, PillHeight);
        if (isChosen) context.DrawRectangle(Brushes.White, OverlayPalette.Outline(0), box.Inflate(5), PillHeight / 2 + 5, PillHeight / 2 + 5);
        else OverlayPalette.Pill(context, box);
        context.DrawText(text, new Point(middle.X - text.Width / 2, middle.Y - text.Height / 2));
    }

    // Only when it stays open, since letting go is not enough then.
    private static void DrawKeys(DrawingContext context, ButtonSymbols symbols, ControlMap map)
    {
        const double glyph = 28, gap = 10, between = 34;
        var (run, close) = (OverlayPalette.Label("Run", 21, OverlayPalette.QuietText), OverlayPalette.Label("Close", 21, OverlayPalette.QuietText));
        var (runs, closes) = (map.ControlFor(PadControl.A), map.ControlFor(PadControl.B));
        var width = ButtonGlyphs.Width(runs, glyph) + gap + run.Width + between + ButtonGlyphs.Width(closes, glyph) + gap + close.Width;
        var x = -width / 2;
        Key(runs, run);
        x += between;
        Key(closes, close);

        void Key(PadControl control, FormattedText label)
        {
            const double top = RadiusY + 84;
            ButtonGlyphs.Draw(context, control, new Point(x, top - glyph / 2), glyph, symbols);
            x += ButtonGlyphs.Width(control, glyph) + gap;
            context.DrawText(label, new Point(x, top - label.Height / 2));
            x += label.Width;
        }
    }
}
