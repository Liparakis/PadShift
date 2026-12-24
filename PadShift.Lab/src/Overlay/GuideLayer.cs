using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using PadShift.Core.Input;
using PadShift.Core.Settings;
using PadShift.Lab.Widgets;
using PixelRect = PadShift.Core.Geometry.PixelRect;

namespace PadShift.Lab.Overlay;

/// <summary>What the overlay explains right now.</summary>
internal enum Guide { None, Welcome, Window, Abilities }

/// <summary>Messages, button hints, and the menu of abilities. Drawn on the display with the pointer.</summary>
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
    private static readonly Hint[] AbilityHints =
    [
        new("On or off", PadControl.DPad), new("Profile", PadControl.LeftBumper, PadControl.RightBumper),
        new("Developer view", PadControl.Y), new("PadShift", PadControl.X), new("Mark moment", PadControl.A),
    ];

    // The same directions as View + D-pad, so the menu teaches a shortcut that also works without looking.
    private static readonly (Abilities Ability, Vector Side)[] Sides =
        [(Abilities.Magnet, new Vector(0, -1)), (Abilities.Slowdown, new Vector(1, 0)), (Abilities.Jumps, new Vector(0, 1))];
    private static readonly Vector TuneSide = new(-1, 0);

    /// <summary>Darkens what is behind a menu, softly towards the edge.</summary>
    public static readonly IBrush Dim = new ImmutableRadialGradientBrush(
    [
        new ImmutableGradientStop(0, Color.FromArgb(240, 0, 0, 0)),
        new ImmutableGradientStop(0.65, Color.FromArgb(225, 0, 0, 0)),
        new ImmutableGradientStop(1, Color.FromArgb(0, 0, 0, 0)),
    ], radiusX: new RelativeScalar(0.5, RelativeUnit.Relative), radiusY: new RelativeScalar(0.5, RelativeUnit.Relative));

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
            Guide.Abilities => AbilityHints,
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

    /// <summary>Which abilities are on. Each pill lies where its D-pad direction points.</summary>
    public static void DrawAbilities(DrawingContext context, Abilities current, PixelRect display, double unit)
    {
        var center = new Point(Middle(display), display.Top + display.Height * 0.44);
        var radius = 240 * unit;
        context.DrawEllipse(Dim, null, center, radius * 2.2, radius * 1.75);
        foreach (var (ability, side) in Sides) DrawPill(context, center + Place(side), AbilityTexts.NameOf(ability), current.HasFlag(ability), unit);
        DrawPill(context, center + Place(TuneSide), "Make it yours", null, unit);
        Eyes.Draw(context, center, unit * 2.2, true);

        // Wide pills need more room beside the middle than above it.
        Vector Place(Vector side) => new(side.X * radius * 1.35, side.Y * radius * 0.72);
    }

    /// <param name="isOn">Null for something that is not turned on or off.</param>
    private static void DrawPill(DrawingContext context, Point middle, string name, bool? isOn, double unit)
    {
        var pill = new Rect(middle.X - 164 * unit, middle.Y - 36 * unit, 328 * unit, 72 * unit);
        var round = pill.Height / 2;
        if (isOn == true) context.DrawRectangle(Brushes.White, OverlayPalette.Outline(0), pill, round, round);
        else OverlayPalette.Pill(context, pill);
        var text = OverlayPalette.Label(name, 27 * unit, isOn == true ? OverlayPalette.InkFill : null);
        if (isOn is null)
        {
            DrawCentered(context, text, middle);
            return;
        }

        // The knob shows the state by its place too, not only by brightness.
        var track = new Rect(pill.Right - 66 * unit, middle.Y - 12 * unit, 42 * unit, 24 * unit);
        var ink = isOn.Value ? OverlayPalette.Ink : OverlayPalette.Light;
        context.DrawRectangle(null, OverlayPalette.Line(ink, 2.5 * unit), track, 12 * unit, 12 * unit);
        context.DrawEllipse(new ImmutableSolidColorBrush(ink), null, new Point(isOn.Value ? track.Right - 12 * unit : track.Left + 12 * unit, middle.Y), 6.5 * unit, 6.5 * unit);
        context.DrawText(text, new Point(pill.Left + 26 * unit, middle.Y - text.Height / 2));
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

    private static void DrawCentered(DrawingContext context, FormattedText text, Point center) =>
        context.DrawText(text, new Point(center.X - text.Width / 2, center.Y - text.Height / 2));
}
