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

    /// <summary>What an island shows: the controls that play a role, and what they do.</summary>
    private sealed record Entry(PadControl[] Controls, FormattedText Label);

    private const double HintSize = 19, GlyphSize = 27, IslandHeight = 48;
    // Inside an island, from its edge, from a button to its name, and to the next button. Then between islands.
    private const double Margin = 18, Gap = 9, Between = 24, Space = 9;
    // How far below its place an island starts.
    private const double Rise = 16;
    private const double MessageSize = 26;
    // What belongs together shares an island.
    private static readonly Hint[][] WindowHints =
    [
        [new("Move", PadControl.LeftStick), new("Resize", PadControl.RightStick), new("Snap", PadControl.DPad)],
        [new("Maximize", PadControl.Y), new("Minimize", PadControl.X)],
        [new("Hold to close", PadControl.B)],
    ];

    private static readonly Hint[][] WelcomeHints =
    [
        [new("Click", PadControl.RightTrigger), new("Slow", PadControl.LeftTrigger)],
        [new("Window", PadControl.LeftBumper)],
        [new("Movement", PadControl.View), new("Quick menu", PadControl.Menu)],
        [new("Hold to stop", PadControl.View, PadControl.Menu) { IsFixed = true }],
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

    /// <summary>Draws one island for each group, side by side.</summary>
    /// <param name="partOf">How far an island has come up, from 0 to 1, by its place from the left.</param>
    public static void DrawHints(DrawingContext context, Guide guide, PixelRect display, double unit, ButtonSymbols symbols, ControlMap map, Func<int, double> partOf)
    {
        var islands = Array.ConvertAll(IslandsOf(guide), hints => Array.ConvertAll(hints, h => new Entry(h.IsFixed ? h.Controls : Array.ConvertAll(h.Controls, map.ControlFor), OverlayPalette.Strong(h.Label, HintSize))));
        if (islands.Length == 0) return;
        var width = islands.Sum(WidthOf) + Space * (islands.Length - 1);

        // A narrow display, such as one standing upright, gets smaller islands instead of cut ones.
        var scale = Math.Min(unit, display.Width * 0.94 / width);
        var corner = new Point(Middle(display) - width * scale / 2, display.Bottom - display.Height * 0.1 - IslandHeight * scale);
        using var _ = context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(corner.X, corner.Y));
        var x = 0.0;
        for (var i = 0; i < islands.Length; i++)
        {
            var part = partOf(i);
            using (context.PushOpacity(part))
            using (context.PushTransform(Matrix.CreateTranslation(x, (1 - part) * Rise))) DrawIsland(context, islands[i], symbols);
            x += WidthOf(islands[i]) + Space;
        }
    }

    private static void DrawIsland(DrawingContext context, Entry[] entries, ButtonSymbols symbols)
    {
        OverlayPalette.Pill(context, new Rect(0, 0, WidthOf(entries), IslandHeight));
        var x = Margin;
        foreach (var entry in entries)
        {
            foreach (var control in entry.Controls)
            {
                ButtonGlyphs.Draw(context, control, new Point(x, (IslandHeight - GlyphSize) / 2), GlyphSize, symbols);
                x += ButtonGlyphs.Width(control, GlyphSize) + Gap;
            }

            context.DrawText(entry.Label, new Point(x, (IslandHeight - entry.Label.Height) / 2));
            x += entry.Label.Width + Between;
        }
    }

    private static double WidthOf(Entry[] entries) => 2 * Margin + Between * (entries.Length - 1) +
        entries.Sum(e => e.Label.Width + e.Controls.Sum(c => ButtonGlyphs.Width(c, GlyphSize) + Gap));

    public static int CountOf(Guide guide) => IslandsOf(guide).Length;

    private static Hint[][] IslandsOf(Guide guide) => guide switch
    {
        Guide.Window => WindowHints,
        Guide.Welcome => WelcomeHints,
        _ => [],
    };

    private static double Middle(PixelRect display) => (display.Left + display.Right) / 2.0;
}
