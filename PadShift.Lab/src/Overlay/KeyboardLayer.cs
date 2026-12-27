using Avalonia;
using Avalonia.Media;
using PadShift.Core.Input;
using PadShift.Core.Typing;
using PadShift.Platform.Windows.Desktop;
using PadShift.Platform.Windows.Native;
using PixelRect = PadShift.Core.Geometry.PixelRect;

namespace PadShift.Lab.Overlay;

/// <summary>Draws the on-screen keyboard. Keys with a button of their own show it, so there is nothing to remember.</summary>
internal static class KeyboardLayer {
    private const double KeyWidth = 84, KeyHeight = 68, Gap = 6, Padding = 18, WordHeight = 52;
    private const double PressSeconds = 0.12;
    private const double SideWidth = 190;
    private static readonly KeyKind[] LeftKeys = [KeyKind.Shift, KeyKind.Backspace, KeyKind.Left, KeyKind.Language];

    private static readonly KeyKind[] RightKeys =
        [KeyKind.Numbers, KeyKind.Space, KeyKind.Right, KeyKind.Enter, KeyKind.Close];

    // Windows switches the language after the key was sent, so the letters are drawn again until it has.
    private const double SettleSeconds = 0.6;

    public static bool IsMoving(KeyboardView view) => MonotonicClock.Now - view.PressedAt < SettleSeconds;

    public static void Draw(
        DrawingContext context,
        KeyboardView view,
        PixelRect display,
        ButtonSymbols symbols,
        ControlMap map,
        double unit
    ) {
        var (left, top, width, height, scale) = PlaceOf(view, display, unit);
        using var opacity = context.PushOpacity(view.Opacity / 100.0);
        using var transform =
            context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(left, top));
        context.DrawRectangle(OverlayPalette.Shade, OverlayPalette.Outline(0), new Rect(0, 0, width, height), 26, 26);
        if (view.Option is not null) {
            KeyboardOptionsLayer.Draw(context, view, new Point(width / 2, height / 2), symbols, map);
            return;
        }

        if (view.Words.Count > 0) DrawWords(context, view, symbols, map);
        else DrawOptionsHint(context, symbols, map);
        DrawKeys(context, view, symbols, map);
    }

    /// <summary>Everything that <see cref="Draw"/> covers.</summary>
    public static Rect AreaOf(KeyboardView view, PixelRect display, double unit) {
        var (left, top, width, height, scale) = PlaceOf(view, display, unit);
        return new Rect(left, top, width * scale, height * scale);
    }

    private static (double Left, double Top, double Width, double Height, double Scale) PlaceOf(
        KeyboardView view,
        PixelRect display,
        double unit
    ) {
        const double width = KeyboardLayout.Columns * KeyWidth + 2 * Padding;
        var isRadial = view.Style == KeyboardStyle.Radial;
        var height = (isRadial ? 2 * RadialKeyboardLayer.Radius + Padding : KeyboardLayout.Rows.Count * KeyHeight) +
                     WordHeight + 2 * Padding;
        var scale = Math.Min(
            unit * view.Size / 100, Math.Min(display.Width * 0.96 / width, display.Height * 0.75 / height)
        );
        var (marginX, marginY) = (display.Width * 0.02, display.Height * 0.06);
        var left = display.Left + marginX + view.Place.X * Math.Max(0, display.Width - 2 * marginX - width * scale);
        var top = display.Top + marginY + view.Place.Y * Math.Max(0, display.Height - 2 * marginY - height * scale);
        return (left, top, width, height, scale);
    }

    private static void DrawKeys(DrawingContext context, KeyboardView view, ButtonSymbols symbols, ControlMap map) {
        const double width = KeyboardLayout.Columns * KeyWidth + 2 * Padding;
        if (view.Style == KeyboardStyle.Radial) {
            RadialKeyboardLayer.Draw(
                context, view, new Point(width / 2, Padding + WordHeight + Padding / 2 + RadialKeyboardLayer.Radius),
                symbols, map
            );
            DrawSide(context, view, Padding, LeftKeys, symbols, map);
            DrawSide(context, view, width - Padding - SideWidth, RightKeys, symbols, map);
            return;
        }

        for (var row = 0; row < KeyboardLayout.Rows.Count; row++) {
            for (var i = 0; i < KeyboardLayout.Rows[row].Count; i++) {
                var key = KeyboardLayout.Rows[row][i];
                var box = new Rect(
                    Padding + key.X * KeyWidth, Padding + WordHeight + row * KeyHeight, key.Width * KeyWidth, KeyHeight
                ).Deflate(Gap / 2);
                var isSelected = view.Style == KeyboardStyle.TwoSticks
                    ? view.Left == (row, i) || view.Right == (row, i)
                    : view.Row == row && view.Index == i;
                DrawKey(context, view, key.Kind, key.ScanCode, box, isSelected, symbols, map);
            }
        }
    }

    // Gone as soon as there are words to suggest.
    private static void DrawOptionsHint(DrawingContext context, ButtonSymbols symbols, ControlMap map) {
        const double glyph = 24, gap = 10, y = Padding + WordHeight / 2;
        var label = OverlayPalette.Label(Texts.Of("keyboard.options"), 21, OverlayPalette.QuietText);
        var control = map.ControlFor(PadControl.View);
        var x = Padding + (KeyboardLayout.Columns * KeyWidth - ButtonGlyphs.Width(control, glyph) - gap - label.Width) /
            2;
        ButtonGlyphs.Draw(context, control, new Point(x, y - glyph / 2), glyph, symbols);
        context.DrawText(label, new Point(x + ButtonGlyphs.Width(control, glyph) + gap, y - label.Height / 2));
    }

    private static void DrawSide(
        DrawingContext context,
        KeyboardView view,
        double left,
        KeyKind[] keys,
        ButtonSymbols symbols,
        ControlMap map
    ) {
        var first = Padding * 1.5 + WordHeight + RadialKeyboardLayer.Radius - keys.Length * KeyHeight / 2;
        for (var i = 0; i < keys.Length; i++)
            DrawKey(
                context, view, keys[i], 0, new Rect(left, first + i * KeyHeight, SideWidth, KeyHeight).Deflate(Gap / 2),
                false, symbols, map
            );
    }

    /// <summary>The button that presses a key directly, or null when the key has to be chosen.</summary>
    private static PadControl? ButtonOf(KeyKind kind, KeyboardStyle style) => (kind, style) switch {
        (KeyKind.Enter, _) => PadControl.Menu,
        (KeyKind.Close, _) => PadControl.B,
        (KeyKind.Shift, KeyboardStyle.TwoSticks) => PadControl.LeftStickClick,
        (KeyKind.Shift, _) => PadControl.LeftTrigger,
        (KeyKind.Numbers, _) => PadControl.RightTrigger,
        (KeyKind.Language, KeyboardStyle.OneByOne) => null,
        (KeyKind.Left, KeyboardStyle.OneByOne) => PadControl.LeftBumper,
        (KeyKind.Right, KeyboardStyle.OneByOne) => PadControl.RightBumper,
        (KeyKind.Space, KeyboardStyle.OneByOne) => PadControl.Y,
        (KeyKind.Backspace, KeyboardStyle.OneByOne) => PadControl.X,
        (KeyKind.Language, _) => PadControl.DPadDown,
        (KeyKind.Left, _) => PadControl.DPadLeft,
        (KeyKind.Right, _) => PadControl.DPadRight,
        (KeyKind.Space, _) => PadControl.RightBumper,
        _ => PadControl.LeftBumper,
    };

    private static void DrawWords(DrawingContext context, KeyboardView view, ButtonSymbols symbols, ControlMap map) {
        var width = KeyboardLayout.Columns * KeyWidth / 3;
        for (var i = 0; i < view.Words.Count; i++) {
            var box = new Rect(Padding + i * width, Padding, width, WordHeight).Deflate(Gap / 2);
            var isSelected = view.Style == KeyboardStyle.OneByOne && view.Row < 0 && view.Index == i;
            if (isSelected) context.DrawRectangle(OverlayPalette.Chosen, null, box, 12, 12);
            DrawText(
                context, view.Words[i], 24, box.Center, isSelected ? OverlayPalette.InkFill : OverlayPalette.QuietText
            );
            if (view.Style == KeyboardStyle.OneByOne) continue;

            // Only the first word has a button, so there is nothing to choose.
            const double glyph = 24;
            ButtonGlyphs.Draw(
                context, map.ControlFor(PadControl.DPadUp), new Point(box.Left + 12, box.Center.Y - glyph / 2), glyph,
                symbols
            );
            break;
        }
    }

    private static void DrawKey(
        DrawingContext context,
        KeyboardView view,
        KeyKind kind,
        int scanCode,
        Rect box,
        bool isSelected,
        ButtonSymbols symbols,
        ControlMap map
    ) {
        var isCharacter = kind == KeyKind.Character;
        var text = isCharacter ? KeyLabels.Of(scanCode, view.IsShifted) : null;

        // Shift shows that it is on by a bar as well, since white already means selected.
        if (isSelected && MonotonicClock.Now - view.PressedAt < PressSeconds) box = box.Deflate(4);
        context.DrawRectangle(
            isSelected ? OverlayPalette.Chosen : isCharacter ? OverlayPalette.Key : OverlayPalette.Tool, null, box, 12,
            12
        );
        var ink = isSelected ? OverlayPalette.InkFill : OverlayPalette.Text;
        if (isCharacter) {
            if (text is not null) DrawText(context, text, 30, box.Center, ink);
            return;
        }

        var name = kind switch {
            KeyKind.Shift => view.IsLocked ? Texts.Of("keyboard.lock") : Texts.Of("keyboard.shift"),
            KeyKind.Language => Texts.Of("keyboard.lang"),
            KeyKind.Space => Texts.Of("keyboard.space"),
            KeyKind.Enter => Texts.Of("keyboard.enter"),
            KeyKind.Backspace => Texts.Of("keyboard.delete"),
            KeyKind.Numbers => "123",
            _ => "",
        };
        var role = ButtonOf(kind, view.Style);
        const double glyph = 24;
        var color = isSelected ? OverlayPalette.Ink : OverlayPalette.Light;
        var icon = kind is KeyKind.Left or KeyKind.Right or KeyKind.Close;
        var label = name.Length > 0 ? OverlayPalette.Label(name, 20, ink) : null;
        var control = role is { } r ? map.ControlFor(r) : (PadControl?) null;
        var controlWidth = control is { } c ? ButtonGlyphs.Width(c, glyph) : 0;
        var content = (icon ? 22 : label?.Width ?? 0) + (control is null ? 0 : controlWidth + 8);
        var x = box.Center.X - content / 2;
        if (control is { } drawn) {
            ButtonGlyphs.Draw(context, drawn, new Point(x, box.Center.Y - glyph / 2), glyph, symbols, color);
            x += controlWidth + 8;
        }

        if (label is not null) context.DrawText(label, new Point(x, box.Center.Y - label.Height / 2));
        if (icon) DrawIcon(context, kind, new Point(x + 11, box.Center.Y), OverlayPalette.Line(color, 2.6));
        if (kind == KeyKind.Shift && view.IsShifted || kind == KeyKind.Numbers && view.IsNumbers)
            context.DrawRectangle(ink, null, new Rect(box.Center.X - 18, box.Bottom - 9, 36, 3.5), 1.75, 1.75);
    }

    private static void DrawIcon(DrawingContext context, KeyKind kind, Point center, IPen pen) {
        if (kind == KeyKind.Close) {
            context.DrawLine(pen, center + new Vector(-7, -7), center + new Vector(7, 7));
            context.DrawLine(pen, center + new Vector(-7, 7), center + new Vector(7, -7));
            return;
        }

        var side = kind == KeyKind.Left ? 1 : -1;
        var tip = center + new Vector(-5 * side, 0);
        context.DrawLine(pen, tip, tip + new Vector(9 * side, -9));
        context.DrawLine(pen, tip, tip + new Vector(9 * side, 9));
    }

    public static void DrawText(DrawingContext context, string text, double size, Point center, IBrush brush) {
        var label = OverlayPalette.Label(text, size, brush);
        context.DrawText(label, new Point(center.X - label.Width / 2, center.Y - label.Height / 2));
    }
}
