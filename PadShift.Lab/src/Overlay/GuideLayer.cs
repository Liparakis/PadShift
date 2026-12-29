using Avalonia;
using Avalonia.Media;
using PadShift.Core.Input;
using PixelRect = PadShift.Core.Geometry.PixelRect;

namespace PadShift.Lab.Overlay;

/// <summary>What the overlay explains right now.</summary>
internal enum Guide {
    None,
    Welcome,
    Window
}

/// <summary>Messages and button hints. Drawn on the display with the pointer.</summary>
internal static class GuideLayer {
    // A message is read once and in passing, so it is larger.
    private const double MessageSize = 23;

    private const double HintSize = 19, GlyphSize = 27, IslandHeight = 48;

    // Inside an island, from its edge, from a button to its name, and to the next button. Then between islands.
    private const double Margin = 18, Gap = 9, Between = 24, Space = 9;

    // How far from its place an island starts.
    private const double Rise = 16;

    // What belongs together shares an island.
    private static Hint[][] WindowHints => [
        [
            new Hint(Texts.Of("guide.move"), PadControl.LeftStick),
            new Hint(Texts.Of("guide.resize"), PadControl.RightStick),
            new Hint(Texts.Of("guide.snap"), PadControl.DPad)
        ],
        [new Hint(Texts.Of("guide.maximize"), PadControl.Y), new Hint(Texts.Of("guide.minimize"), PadControl.X)],
        [new Hint(Texts.Of("guide.hold_to_close"), PadControl.B)]
    ];

    private static Hint[][] WelcomeHints => [
        [
            new Hint(Texts.Of("guide.click"), PadControl.RightTrigger),
            new Hint(Texts.Of("guide.slow"), PadControl.LeftTrigger)
        ],
        [new Hint(Texts.Of("guide.window"), PadControl.LeftBumper)],
        [
            new Hint(Texts.Of("guide.switch_window"), PadControl.View),
            new Hint(Texts.Of("common.quick_menu"), PadControl.Menu)
        ],
        [new Hint(Texts.Of("guide.hold_to_stop"), PadControl.View, PadControl.Menu) { IsFixed = true }]
    ];

    /// <param name="part">How far it has come down from the top edge, from 0 to 1.</param>
    public static void DrawMessage(
        DrawingContext context,
        OverlayMessage message,
        PixelRect display,
        double unit,
        double part
    ) {
        const double mark = 30, room = 14;
        var beside = mark + room + Gap + Margin + 4;
        var label = OverlayPalette.Strong(
            message.Text, MessageSize,
            width: Math.Max(80, Math.Min(display.Width / unit * 0.8, display.Width / unit * 0.96 - beside))
        );
        var width = label.Width + beside;
        var box = new Rect(0, 0, width, label.Height + 28);
        using var opacity = context.PushOpacity(part);
        using var place = context.PushTransform(
            Matrix.CreateScale(unit, unit) * Matrix.CreateTranslation(
                Middle(display) - width * unit / 2, display.Top + (26 - (1 - part) * Rise) * unit
            )
        );
        OverlayPalette.Pill(context, box);
        var spot = new Point(room + mark / 2, box.Center.Y);
        if (message.IsWarning) {
            // A warning carries its own sign instead of the eyes, since there is no warning color.
            context.DrawLine(
                OverlayPalette.Line(OverlayPalette.Light, 3), spot - new Vector(0, 8), spot + new Vector(0, 2.5)
            );
            context.DrawEllipse(Brushes.White, null, spot + new Vector(0, 7.5), 1.9, 1.9);
        } else Eyes.Draw(context, spot, 1, message.IsAwake, true);

        context.DrawText(label, new Point(room + mark + Gap, box.Center.Y - label.Height / 2));
    }

    /// <summary>Draws one island for each group, side by side.</summary>
    /// <param name="partOf">How far an island has come up, from 0 to 1, by its place from the left.</param>
    public static void DrawHints(
        DrawingContext context,
        Guide guide,
        PixelRect display,
        double unit,
        ButtonSymbols symbols,
        ControlMap map,
        Func<int, double> partOf
    ) {
        var islands = Array.ConvertAll(
            IslandsOf(guide),
            hints => Array.ConvertAll(
                hints,
                h => new Entry(
                    h.IsFixed ? h.Controls : Array.ConvertAll(h.Controls, map.ControlFor),
                    OverlayPalette.Strong(h.Label, HintSize)
                )
            )
        );
        if (islands.Length == 0) return;
        var width = islands.Sum(WidthOf) + Space * (islands.Length - 1);

        // A narrow display, such as one standing upright, gets smaller islands instead of cut ones.
        var scale = Math.Min(unit, display.Width * 0.94 / width);
        var corner = new Point(
            Middle(display) - width * scale / 2, display.Bottom - display.Height * 0.1 - IslandHeight * scale
        );
        using var _ = context.PushTransform(
            Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(corner.X, corner.Y)
        );
        var x = 0.0;
        for (var i = 0; i < islands.Length; i++) {
            var part = partOf(i);
            using (context.PushOpacity(part))
            using (context.PushTransform(Matrix.CreateTranslation(x, (1 - part) * Rise)))
                DrawIsland(context, islands[i], symbols);
            x += WidthOf(islands[i]) + Space;
        }
    }

    private static void DrawIsland(DrawingContext context, Entry[] entries, ButtonSymbols symbols) {
        OverlayPalette.Pill(context, new Rect(0, 0, WidthOf(entries), IslandHeight));
        var x = Margin;
        foreach (var entry in entries) {
            foreach (var control in entry.Controls) {
                ButtonGlyphs.Draw(context, control, new Point(x, (IslandHeight - GlyphSize) / 2), GlyphSize, symbols);
                x += ButtonGlyphs.Width(control, GlyphSize) + Gap;
            }

            context.DrawText(entry.Label, new Point(x, (IslandHeight - entry.Label.Height) / 2));
            x += entry.Label.Width + Between;
        }
    }

    private static double WidthOf(Entry[] entries) {
        return 2 * Margin + Between * (entries.Length - 1) +
               entries.Sum(e =>
                   e.Label.Width + e.Controls.Sum(c =>
                       ButtonGlyphs.Width(c, GlyphSize) + Gap
                   )
               );
    }

    public static int CountOf(Guide guide) {
        return IslandsOf(guide).Length;
    }

    private static Hint[][] IslandsOf(Guide guide) {
        return guide switch {
            Guide.Window => WindowHints,
            Guide.Welcome => WelcomeHints,
            _ => []
        };
    }

    private static double Middle(PixelRect display) {
        return (display.Left + display.Right) / 2.0;
    }

    // Controls are roles, shown as the control that plays them, except where IsFixed says otherwise.
    private sealed record Hint(string Label, params PadControl[] Controls) {
        public bool IsFixed { get; init; }
    }

    /// <summary>What an island shows: the controls that play a role, and what they do.</summary>
    private sealed record Entry(PadControl[] Controls, FormattedText Label);
}
