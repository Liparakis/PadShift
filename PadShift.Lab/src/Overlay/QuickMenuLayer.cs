using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;

namespace PadShift.Lab.Overlay;

/// <summary>
///     Draws the wheel of the quick menu and of the movement menu: a slice lies exactly where the stick points, and
///     the middle says what happens next.
/// </summary>
internal static class QuickMenuLayer {
    private const double Outer = 330,
        Inner = 142,
        Gap = 8,
        IconSize = 46,
        TextSize = 21,
        Pushed = 14,
        SwitchHeight = 19;

    // Down to the island below the wheel.
    private const double Lowest = Outer + 82;

    /// <summary>From the middle to the outer edge, before scaling.</summary>
    public const double Radius = Outer + 4;

    private static readonly IBrush EmptyFill = new ImmutableSolidColorBrush(Color.FromArgb(120, 16, 16, 20));

    // PadShift's own window has nothing bright behind the wheel, so its slices are as light as the other buttons there.
    private static readonly IBrush EditedSlice = new ImmutableSolidColorBrush(Color.FromRgb(43, 38, 39)),
        EditedMiddle = new ImmutableSolidColorBrush(Color.FromRgb(32, 26, 27));

    private static readonly IPen Edge = OverlayPalette.Line(Color.FromArgb(60, 255, 255, 255), 1.2);

    private static readonly Geometry[] Slices =
        [.. Enumerable.Range(0, QuickMenuLayout.Places).Select(p => Slice(p, 1, default))];

    /// <param name="nameOf">The name of an action, by its ID.</param>
    /// <param name="abilities">The abilities that are on.</param>
    /// <param name="middle">See <see cref="PlaceOn" />, like the scale.</param>
    public static void Draw(
        DrawingContext context,
        Point middle,
        double scale,
        QuickMenuView view,
        Func<string, string> nameOf,
        ButtonSymbols symbols,
        ControlMap map,
        Abilities abilities,
        AppFaces? faces = null
    ) {
        using var _ = context.PushTransform(
            Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(middle.X, middle.Y)
        );
        DrawWheel(context, view, nameOf, symbols, map, abilities, false, faces);

        // How to get out without doing anything.
        if (view.StaysOpen) DrawIsland(context, Texts.Of("common.close"), map.ControlFor(PadControl.B), symbols);
        else if (view.Chosen is not null)
            DrawIsland(context, Texts.Of("quick_menu.back_to_the_middle_to"), null, symbols);
    }

    /// <summary>Where the user wants a wheel, and how large. It is always completely on the display.</summary>
    /// <param name="unit">The scale that suits the display.</param>
    public static (Point Middle, double Scale) PlaceOn(Rect display, double unit, LabSettings settings, Point pointer) {
        // A narrow display, such as one standing upright, gets a smaller menu.
        var most = Math.Min(
            display.Width * 0.94 / (2 * (Outer + Pushed)), display.Height * 0.94 / (Outer + Pushed + Lowest)
        );
        var scale = Math.Min(unit, most) * settings.WheelSize;
        var (side, below) = ((Outer + Pushed) * scale, Lowest * scale);
        var usual = new Point(display.Center.X, display.Top + display.Height * 0.48);
        var wanted = (WheelPlace) (int) settings.WheelPlace switch {
            WheelPlace.Left => usual.WithX(display.Left + 1.12 * side),
            WheelPlace.Right => usual.WithX(display.Right - 1.12 * side),
            WheelPlace.Pointer => pointer,
            _ => usual
        };
        return (
            new Point(
                Between(wanted.X, display.Left + side, display.Right - side),
                Between(wanted.Y, display.Top + side, display.Bottom - below)
            ), scale);

        // On a display that is too small for both ends, the first one wins.
        static double Between(double value, double first, double last) {
            return Math.Max(first, Math.Min(value, last));
        }
    }

    /// <summary>Everything that <see cref="Draw" /> covers.</summary>
    public static Rect AreaOf(Point middle, double scale) {
        return new Rect(
            middle.X - (Outer + Pushed) * scale, middle.Y - (Outer + Pushed) * scale, 2 * (Outer + Pushed) * scale,
            (Outer + Pushed + Lowest) * scale
        );
    }

    /// <summary>
    ///     Only the wheel, around the origin. The editor in PadShift's window shows it too, so what is edited looks
    ///     like
    ///     what opens.
    /// </summary>
    public static void DrawWheel(
        DrawingContext context,
        QuickMenuView view,
        Func<string, string> nameOf,
        ButtonSymbols symbols,
        ControlMap map,
        Abilities abilities,
        bool isEditing,
        AppFaces? faces = null
    ) {
        for (var place = 0; place < QuickMenuLayout.Places; place++)
            DrawSlice(context, view, place, nameOf, abilities, isEditing, faces);
        context.DrawEllipse(isEditing ? EditedMiddle : OverlayPalette.Shade, Edge, default, Inner - Gap, Inner - Gap);
        var choice = view.Chosen is { } chosen ? view.Layout.Actions[chosen] : null;
        if (isEditing) {
            if (view.Chosen is null) {
                DrawHint(
                    context, 0, Texts.Of("common.hold"), map.ControlFor(PadControl.Menu), symbols, 25,
                    OverlayPalette.Text
                );
            } else {
                DrawChoice(
                    context, choice is null ? Texts.Of("quick_menu.empty") : nameOf(choice),
                    Texts.Of("quick_menu.change"), null, symbols, map
                );
            }
        } else if (choice is not null) {
            var ability = LabCommands.AbilityOf(choice);
            OpenWindow? window = view.Windows is { } windows && windows.TryGetValue(choice, out var open) ? open : null;
            var verb = window is not null ? "go_there" :
                ability == Abilities.None ? "run" :
                abilities.HasFlag(ability) ? "turn_off" : "turn_on";
            DrawChoice(
                context, window?.Name ?? nameOf(choice), Texts.Of("wheel." + verb),
                view.StaysOpen ? null :
                BuiltInActions.Find(choice)?.Repeats == true ? Texts.Of("quick_menu.hold_for_more") :
                Texts.Of("wheel.let_go." + verb), symbols, map
            );
        } else {
            // The thumb that holds View cannot reach the left stick.
            var stick = view is { IsMovement: true, StaysOpen: false } ? PadControl.RightStick : PadControl.LeftStick;
            DrawHint(
                context, view.StaysOpen ? 0 : -17, Texts.Of("quick_menu.point"), map.ControlFor(stick), symbols, 27,
                OverlayPalette.Text
            );
            if (!view.StaysOpen) {
                DrawLine(
                    context, 24,
                    view.WillClose ? Texts.Of("quick_menu.let_go_to_close") : Texts.Of("quick_menu.or_let_go_it_stays"),
                    19, OverlayPalette.QuietText
                );
            }
        }
    }

    private static void DrawSlice(
        DrawingContext context,
        QuickMenuView view,
        int place,
        Func<string, string> nameOf,
        Abilities abilities,
        bool isEditing,
        AppFaces? faces
    ) {
        var angle = place * 2 * Math.PI / QuickMenuLayout.Places;
        var way = new Vector(Math.Sin(angle), -Math.Cos(angle));
        var isChosen = view.Chosen == place;

        // In the editor the focus is an outline, and that stays in place.
        using var _ = context.PushTransform(Matrix.CreateTranslation(isChosen && !isEditing ? way * Pushed : default));
        if (view.Layout.Actions[place] is not { } action) {
            context.DrawGeometry(
                isChosen ? OverlayPalette.Chosen : isEditing ? EditedSlice : EmptyFill, null, Slices[place]
            );
            if (!isEditing) return;
            var (at, pen) = ((Point) (way * (Outer + Inner) / 2),
                OverlayPalette.Line(isChosen ? OverlayPalette.Ink : OverlayPalette.Light, 3));
            context.DrawLine(pen, at - new Vector(13, 0), at + new Vector(13, 0));
            context.DrawLine(pen, at - new Vector(0, 13), at + new Vector(0, 13));
            return;
        }

        context.DrawGeometry(
            isChosen ? OverlayPalette.Chosen : isEditing ? EditedSlice : OverlayPalette.Shade,
            isChosen ? OverlayPalette.Outline(0) : Edge, Slices[place]
        );
        var ink = isChosen ? OverlayPalette.Ink : OverlayPalette.Light;
        OpenWindow? window = view.Windows is { } windows && windows.TryGetValue(action, out var open) ? open : null;
        var face = window is { } known ? faces?.Of(known) : null;
        var text = OverlayPalette.Centered(
            window is { } named ? LabelOf(view, named, face) : nameOf(action), TextSize,
            isChosen ? OverlayPalette.InkFill : OverlayPalette.Text, 138
        );
        var middle = (Point) (way * ((Outer + Inner) / 2 + 4));
        var ability = LabCommands.AbilityOf(action);
        var hasSwitch = ability != Abilities.None && !isEditing;
        var top = middle.Y - (IconSize + 6 + text.Height + (hasSwitch ? SwitchHeight + 8 : 0)) / 2;
        const double scale = IconSize / 24;
        if (face is not null) context.DrawImage(face.Icon, new Rect(middle.X - IconSize / 2, top, IconSize, IconSize));
        else using (context.PushTransform(
                   Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(middle.X - IconSize / 2, top)
               )) {
            context.DrawGeometry(null, OverlayPalette.Line(ink, 1.5), ActionIcons.Shape(action));
        }

        context.DrawText(text, new Point(middle.X - text.MaxTextWidth / 2, top + IconSize + 6));
        if (hasSwitch) {
            DrawSwitch(
                context, new Point(middle.X, top + IconSize + 14 + text.Height + SwitchHeight / 2),
                abilities.HasFlag(ability), ink
            );
        }
    }

    // The app is enough, unless it has another window here.
    private static string LabelOf(QuickMenuView view, OpenWindow window, AppFaces.Face? face) {
        return face is not null && view.Windows!.Values.Count(w => w.App == window.App) == 1 ? face.Name : window.Name;
    }

    // The knob shows the state by its place too, not only by brightness.
    private static void DrawSwitch(DrawingContext context, Point middle, bool isOn, Color ink) {
        const double width = 36, round = SwitchHeight / 2;
        var track = new Rect(middle.X - width / 2, middle.Y - round, width, SwitchHeight);
        context.DrawRectangle(null, OverlayPalette.Line(ink, 2.2), track, round, round);
        var knob = new Point(isOn ? track.Right - round : track.Left + round, middle.Y);
        context.DrawEllipse(
            isOn ? new ImmutableSolidColorBrush(ink) : null, OverlayPalette.Line(ink, 2.2), knob, 4.5, 4.5
        );
    }

    private static void DrawChoice(
        DrawingContext context,
        string name,
        string verb,
        string? held,
        ButtonSymbols symbols,
        ControlMap map
    ) {
        var text = OverlayPalette.Centered(name, 29, OverlayPalette.Text, 2 * Inner - 74);
        context.DrawText(text, new Point(-text.MaxTextWidth / 2, -14 - text.Height / 2));
        var below = text.Height / 2 + 16;
        if (held is null)
            DrawHint(context, below, verb, map.ControlFor(PadControl.A), symbols, 20, OverlayPalette.QuietText);
        else DrawLine(context, below, held, 20, OverlayPalette.QuietText);
    }

    // Below the wheel, in the same look as the hints on the desktop.
    private static void DrawIsland(DrawingContext context, string text, PadControl? control, ButtonSymbols symbols) {
        const double y = Outer + 54, height = 48, glyph = 27, gap = 9, margin = 18;
        var label = OverlayPalette.Strong(text, 19);
        var mark = control is { } shown ? ButtonGlyphs.Width(shown, glyph) + gap : 0;
        var width = mark + label.Width + 2 * margin;
        OverlayPalette.Pill(context, new Rect(-width / 2, y - height / 2, width, height));
        if (control is { } drawn)
            ButtonGlyphs.Draw(context, drawn, new Point(margin - width / 2, y - glyph / 2), glyph, symbols);
        context.DrawText(label, new Point(margin - width / 2 + mark, y - label.Height / 2));
    }

    private static void DrawLine(DrawingContext context, double y, string text, double size, IBrush brush) {
        var label = OverlayPalette.Label(text, size, brush);
        context.DrawText(label, new Point(-label.Width / 2, y - label.Height / 2));
    }

    private static void DrawHint(
        DrawingContext context,
        double y,
        string text,
        PadControl control,
        ButtonSymbols symbols,
        double size,
        IBrush brush
    ) {
        var label = OverlayPalette.Label(text, size, brush);
        var (glyph, gap) = (size * 1.3, size * 0.45);
        var x = -(ButtonGlyphs.Width(control, glyph) + gap + label.Width) / 2;
        ButtonGlyphs.Draw(context, control, new Point(x, y - glyph / 2), glyph, symbols);
        context.DrawText(label, new Point(x + ButtonGlyphs.Width(control, glyph) + gap, y - label.Height / 2));
    }

    // The gap is as wide at the inner edge as at the outer one.
    public static Geometry Slice(int place, double scale, Point center) {
        var (middle, half) = (place * 2 * Math.PI / QuickMenuLayout.Places, Math.PI / QuickMenuLayout.Places);
        var slice = new StreamGeometry();
        using var path = slice.Open();
        path.BeginFigure(At(Inner, -1));
        path.LineTo(At(Outer, -1));
        path.ArcTo(At(Outer, 1), new Size(Outer * scale, Outer * scale), 0, false, SweepDirection.Clockwise);
        path.LineTo(At(Inner, 1));
        path.ArcTo(At(Inner, -1), new Size(Inner * scale, Inner * scale), 0, false, SweepDirection.CounterClockwise);
        path.EndFigure(true);
        return slice;

        Point At(double radius, int side) {
            var angle = middle + side * (half - Math.Asin(Gap / 2 / radius));
            return center + new Vector(Math.Sin(angle), -Math.Cos(angle)) * radius * scale;
        }
    }
}
