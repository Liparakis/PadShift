using Avalonia;
using Avalonia.Media;
using PadShift.Core.Input;
using PixelRect = PadShift.Core.Geometry.PixelRect;

namespace PadShift.Lab.Overlay;

/// <summary>What the overlay explains right now.</summary>
internal enum Guide { None, Welcome, Window }

/// <summary>Messages and button hints. Drawn on the display with the pointer.</summary>
internal static class GuideLayer
{
    // Controls are roles, shown as the control that plays them, except where IsFixed says otherwise.
    private sealed record Hint(string Label, params PadControl[] Controls)
    {
        public bool IsFixed { get; init; }
    }

    private const double HintSize = 21;
    private const double MessageSize = 26;
    private static readonly Hint[] WindowHints =
    [
        new("Move", PadControl.LeftStick), new("Resize", PadControl.RightStick), new("Snap", PadControl.DPad),
        new("Maximize", PadControl.Y), new("Minimize", PadControl.X), new("Hold to close", PadControl.B),
    ];

    public static void DrawMessage(DrawingContext context, OverlayMessage message, PixelRect display, double unit)
    {
        var label = OverlayPalette.Label(message.Text, MessageSize * unit);
        label.MaxTextWidth = display.Width * 0.8;
        var mark = 34 * unit;
        var width = label.Width + mark + 56 * unit;
        var box = new Rect(Middle(display) - width / 2, display.Top + 26 * unit, width, label.Height + 26 * unit);
        OverlayPalette.Pill(context, box);
        var spot = new Point(box.Left + 22 * unit + mark / 2, box.Center.Y);
        if (message.IsWarning)
        {
            // A warning carries its own sign instead of the eyes, since there is no warning color.
            context.DrawLine(OverlayPalette.Line(OverlayPalette.Light, 3.5 * unit), spot - new Vector(0, 10 * unit), spot + new Vector(0, 3 * unit));
            context.DrawEllipse(Brushes.White, null, spot + new Vector(0, 9 * unit), 2.2 * unit, 2.2 * unit);
        }
        else Eyes.Draw(context, spot, unit * 1.2, message.IsAwake);

        context.DrawText(label, new Point(spot.X + mark / 2 + 10 * unit, box.Center.Y - label.Height / 2));
    }

    public static void DrawHints(DrawingContext context, Guide guide, PixelRect display, double unit, ButtonSymbols symbols, ControlMap map)
    {
        var hints = guide switch
        {
            Guide.Window => WindowHints,
            Guide.Welcome => WelcomeHints,
            _ => [],
        };
        if (hints.Length == 0) return;

        var controls = Array.ConvertAll(hints, h => h.IsFixed ? h.Controls : Array.ConvertAll(h.Controls, map.ControlFor));
        const double glyph = HintSize * 1.45, gap = HintSize * 0.45, between = HintSize * 1.5, margin = HintSize * 1.3, height = HintSize * 2.8;
        var labels = Array.ConvertAll(hints, h => OverlayPalette.Label(h.Label, HintSize, OverlayPalette.QuietText));
        var width = margin * 2 + between * (hints.Length - 1);
        for (var i = 0; i < hints.Length; i++)
        {
            width += labels[i].Width;
            foreach (var control in controls[i]) width += ButtonGlyphs.Width(control, glyph) + gap;
        }

        // A narrow display, such as one standing upright, gets a smaller bar instead of a cut one.
        var scale = Math.Min(unit, display.Width * 0.94 / width);
        var top = display.Bottom - display.Height * 0.1 - height * scale;
        var corner = new Point(Middle(display) - width * scale / 2, top);
        using var _ = context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(corner.X, corner.Y));
        OverlayPalette.Pill(context, new Rect(0, 0, width, height));
        var x = margin;
        for (var i = 0; i < hints.Length; i++)
        {
            foreach (var control in controls[i])
            {
                ButtonGlyphs.Draw(context, control, new Point(x, (height - glyph) / 2), glyph, symbols);
                x += ButtonGlyphs.Width(control, glyph) + gap;
            }

            context.DrawText(labels[i], new Point(x, (height - labels[i].Height) / 2));
            x += labels[i].Width + between;
        }
    }

    private static readonly Hint[] WelcomeHints =
    [
        new("Click", PadControl.RightTrigger),
        new("Slow", PadControl.LeftTrigger),
        new("Window", PadControl.LeftBumper),
        new("Movement", PadControl.View),
        new("Quick menu", PadControl.Menu),
        new("Hold to stop", PadControl.View, PadControl.Menu) { IsFixed = true },
    ];

    private static double Middle(PixelRect display) => (display.Left + display.Right) / 2.0;
}
