using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using PadShift.Core.Input;
using PadShift.Core.Settings;
using PadShift.Core.Typing;
using PadShift.Platform.Windows.Desktop;
using PadShift.Platform.Windows.Native;
using PixelRect = PadShift.Core.Geometry.PixelRect;

namespace PadShift.Lab.Overlay;

/// <summary>Draws the on-screen keyboard. Keys with a button of their own show it, so there is nothing to remember.</summary>
internal static class KeyboardLayer
{
    private const double KeyWidth = 84, KeyHeight = 68, Gap = 6, Padding = 18, WordHeight = 52;
    private const double PressSeconds = 0.12;
    // Windows switches the language after the key was sent, so the letters are drawn again until it has.
    private const double SettleSeconds = 0.6;
    private static readonly IBrush KeyFill = new ImmutableSolidColorBrush(Color.FromArgb(255, 44, 44, 50));
    private static readonly IBrush ToolFill = new ImmutableSolidColorBrush(Color.FromArgb(255, 28, 28, 33));

    public static bool IsMoving(KeyboardView view) => MonotonicClock.Now - view.PressedAt < SettleSeconds;

    public static void Draw(DrawingContext context, KeyboardView view, PixelRect display, System.Numerics.Vector2 pointer, ButtonSymbols symbols, ControlMap map, double unit)
    {
        const double width = KeyboardLayout.Columns * KeyWidth + 2 * Padding;
        var height = KeyboardLayout.Rows.Count * KeyHeight + WordHeight + 2 * Padding;
        var scale = Math.Min(unit, display.Width * 0.96 / width);
        var left = (display.Left + display.Right - width * scale) / 2;

        // Away from the pointer, which is usually on the text field.
        var margin = display.Height * 0.06;
        var isBelow = pointer.Y < (display.Top + display.Bottom) / 2f;
        var top = isBelow ? display.Bottom - margin - height * scale : display.Top + margin;
        using var _ = context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(left, top));
        context.DrawRectangle(OverlayPalette.Shade, OverlayPalette.Outline(0), new Rect(0, 0, width, height), 26, 26);
        DrawWords(context, view);
        for (var row = 0; row < KeyboardLayout.Rows.Count; row++)
        {
            for (var i = 0; i < KeyboardLayout.Rows[row].Count; i++)
            {
                var key = KeyboardLayout.Rows[row][i];
                var box = new Rect(Padding + key.X * KeyWidth, Padding + WordHeight + row * KeyHeight, key.Width * KeyWidth, KeyHeight).Deflate(Gap / 2);
                DrawKey(context, view, key, box, view.Row == row && view.Index == i, symbols, map);
            }
        }
    }

    private static void DrawWords(DrawingContext context, KeyboardView view)
    {
        var width = KeyboardLayout.Columns * KeyWidth / 3;
        for (var i = 0; i < view.Words.Count; i++)
        {
            var box = new Rect(Padding + i * width, Padding, width, WordHeight).Deflate(Gap / 2);
            var isSelected = view.Row < 0 && view.Index == i;
            if (isSelected) context.DrawRectangle(Brushes.White, null, box, 12, 12);
            DrawText(context, view.Words[i], 24, box.Center, isSelected ? OverlayPalette.InkFill : OverlayPalette.QuietText);
        }
    }

    private static void DrawKey(DrawingContext context, KeyboardView view, KeyboardKey key, Rect box, bool isSelected, ButtonSymbols symbols, ControlMap map)
    {
        var isCharacter = key.Kind == KeyKind.Character;
        var text = isCharacter ? KeyLabels.Of(key.ScanCode, view.IsShifted) : null;

        // Shift shows that it is on by a bar as well, since white already means selected.
        if (isSelected && MonotonicClock.Now - view.PressedAt < PressSeconds) box = box.Deflate(4);
        context.DrawRectangle(isSelected ? Brushes.White : isCharacter ? KeyFill : ToolFill, null, box, 12, 12);
        var ink = isSelected ? OverlayPalette.InkFill : OverlayPalette.Text;
        if (isCharacter)
        {
            if (text is not null) DrawText(context, text, 30, box.Center, ink);
            return;
        }

        var (name, role) = key.Kind switch
        {
            KeyKind.Shift => (view.IsLocked ? "Lock" : "Shift", (PadControl?)PadControl.LeftTrigger),
            KeyKind.Language => ("Lang", null),
            KeyKind.Left => ("", PadControl.LeftBumper),
            KeyKind.Space => ("Space", PadControl.Y),
            KeyKind.Right => ("", PadControl.RightBumper),
            KeyKind.Enter => ("Enter", PadControl.Menu),
            KeyKind.Backspace => ("Delete", PadControl.X),
            _ => ("", PadControl.B),
        };
        const double glyph = 24;
        var color = isSelected ? OverlayPalette.Ink : OverlayPalette.Light;
        var icon = key.Kind is KeyKind.Left or KeyKind.Right or KeyKind.Close;
        var label = name.Length > 0 ? OverlayPalette.Label(name, 20, ink) : null;
        var control = role is { } r ? map.ControlFor(r) : (PadControl?)null;
        var controlWidth = control is { } c ? ButtonGlyphs.Width(c, glyph) : 0;
        var content = (icon ? 22 : label?.Width ?? 0) + (control is null ? 0 : controlWidth + 8);
        var x = box.Center.X - content / 2;
        if (control is { } drawn)
        {
            ButtonGlyphs.Draw(context, drawn, new Point(x, box.Center.Y - glyph / 2), glyph, symbols, color);
            x += controlWidth + 8;
        }

        if (label is not null) context.DrawText(label, new Point(x, box.Center.Y - label.Height / 2));
        if (icon) DrawIcon(context, key.Kind, new Point(x + 11, box.Center.Y), OverlayPalette.Line(color, 2.6));
        if (key.Kind == KeyKind.Shift && view.IsShifted) context.DrawRectangle(ink, null, new Rect(box.Center.X - 18, box.Bottom - 9, 36, 3.5), 1.75, 1.75);
    }

    private static void DrawIcon(DrawingContext context, KeyKind kind, Point center, IPen pen)
    {
        if (kind == KeyKind.Close)
        {
            context.DrawLine(pen, center + new Vector(-7, -7), center + new Vector(7, 7));
            context.DrawLine(pen, center + new Vector(-7, 7), center + new Vector(7, -7));
            return;
        }

        var side = kind == KeyKind.Left ? 1 : -1;
        var tip = center + new Vector(-5 * side, 0);
        context.DrawLine(pen, tip, tip + new Vector(9 * side, -9));
        context.DrawLine(pen, tip, tip + new Vector(9 * side, 9));
    }

    private static void DrawText(DrawingContext context, string text, double size, Point center, IBrush brush)
    {
        var label = OverlayPalette.Label(text, size, brush);
        context.DrawText(label, new Point(center.X - label.Width / 2, center.Y - label.Height / 2));
    }
}
