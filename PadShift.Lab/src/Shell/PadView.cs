using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using PadShift.Core.Input;
using PadShift.Lab.Overlay;
using Vector = Avalonia.Vector;

namespace PadShift.Lab.Shell;

/// <summary>The rendered controller, doing what the real one does: sticks tilt, triggers sink, buttons light up.</summary>
internal sealed class PadView : Control
{
    /// <summary>Room above the sheet for the triggers.</summary>
    public const double Headroom = 8;
    private const double StickTravel = 9;
    private const double TriggerTravel = 5;
    private const double Faded = 0.22;
    private const double SmallestDetailed = 200;
    private static readonly Geometry Arrow = Geometry.Parse("M-4.5 2.5L0 -2.5L4.5 2.5");
    private static readonly Rect Sheet = new(0, -Headroom, ControllerArt.SheetWidth, ControllerArt.SheetHeight + Headroom);

    private readonly ControllerArt _art;
    private readonly ControllerType _type;
    private readonly Theme _theme;
    private readonly ControllerImages _images;
    private PadState _reading;

    public PadView(ControllerType type, Theme theme, double width)
    {
        (_type, _theme, _art) = (type, theme, ControllerArt.Of(type));
        _images = ControllerImages.Of(type, theme, width < SmallestDetailed);
        Width = width;
        Height = width * (ControllerArt.SheetHeight + Headroom) / ControllerArt.SheetWidth;
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.HighQuality);
    }

    /// <summary>What the controller does now. Only a visible difference is drawn again.</summary>
    public PadState Reading
    {
        set
        {
            var next = value with
            {
                LeftStick = Rounded(value.LeftStick), RightStick = Rounded(value.RightStick),
                LeftTrigger = MathF.Round(value.LeftTrigger, 2), RightTrigger = MathF.Round(value.RightTrigger, 2),
            };
            if (next == _reading) return;
            _reading = next;
            InvalidateVisual();
        }
    }

    /// <summary>The controls to show clearly while the rest fades, or null for all of them.</summary>
    public IReadOnlyCollection<PadControl>? Clear { get; init; }

    /// <summary>Controls that do something else than on a new profile. Marked with a dot.</summary>
    public IReadOnlyCollection<PadControl> Remapped { get; init; } = [];

    /// <summary>Whether PadShift acts on the controller. The drawing dims while it does not.</summary>
    public bool IsAwake { get; init; } = true;

    public override void Render(DrawingContext context)
    {
        var scale = Width / ControllerArt.SheetWidth;
        using var place = context.PushTransform(Matrix.CreateTranslation(0, Headroom) * Matrix.CreateScale(scale, scale));
        if (!IsAwake)
        {
            // Solid below, so what is behind the window does not show through a dimmed controller.
            foreach (var part in new[] { _images.Triggers, _images.Bumpers, _images.Body })
            {
                var area = PlaceOf(part);
                using (context.PushOpacityMask(new ImageBrush(part.Image) { Stretch = Stretch.Fill }, area)) context.FillRectangle(_theme.Paper, area);
            }
        }

        using var awake = context.PushOpacity(IsAwake ? 1 : 0.45);
        DrawShoulder(context, PadControl.LeftTrigger, _images.Triggers, _reading.LeftTrigger);
        DrawShoulder(context, PadControl.RightTrigger, _images.Triggers, _reading.RightTrigger);
        DrawShoulder(context, PadControl.LeftBumper, _images.Bumpers, IsDown(PadControl.LeftBumper) ? 1 : 0);
        DrawShoulder(context, PadControl.RightBumper, _images.Bumpers, IsDown(PadControl.RightBumper) ? 1 : 0);
        DrawPiece(context, _images.Body, Sheet);
        DrawStick(context, PadControl.LeftStick, _reading.LeftStick);
        DrawStick(context, PadControl.RightStick, _reading.RightStick);
        DrawDPad(context);
        if (Width >= SmallestDetailed)
        {
            DrawWays(context, PadControl.LeftStick, _reading.LeftStick);
            DrawWays(context, PadControl.RightStick, _reading.RightStick);
        }

        foreach (var control in (ReadOnlySpan<PadControl>)[PadControl.A, PadControl.B, PadControl.X, PadControl.Y]) DrawButton(context, control);
        DrawSmall(context, PadControl.View);
        DrawSmall(context, PadControl.Menu);
        foreach (var control in Remapped)
        {
            var box = BoxOf(control);
            context.DrawEllipse(_theme.Ink, null, box.TopRight + new Vector(-box.Width * 0.08, box.Height * 0.08), 3.5, 3.5);
        }
    }

    private static Rect PlaceOf(ControllerImages.Piece piece) =>
        new(Sheet.X + piece.Area.X * Sheet.Width, Sheet.Y + piece.Area.Y * Sheet.Height, piece.Area.Width * Sheet.Width, piece.Area.Height * Sheet.Height);

    private static Vector2 Rounded(Vector2 stick) => new(MathF.Round(stick.X, 2), MathF.Round(stick.Y, 2));

    /// <summary>Draws one piece of an image, moved, and covered with ink as far as it is pressed.</summary>
    /// <param name="pressed">From 0 to 1. Fills from the bottom.</param>
    private void DrawPiece(DrawingContext context, ControllerImages.Piece piece, Rect box, Vector offset = default, double pressed = 0)
    {
        var whole = PlaceOf(piece);
        var shown = box.Intersect(whole);
        if (shown.Width <= 0 || shown.Height <= 0) return;
        var scale = piece.Image.Size.Width / whole.Width;
        var source = new Rect((shown.X - whole.X) * scale, (shown.Y - whole.Y) * scale, shown.Width * scale, shown.Height * scale);
        var place = shown.Translate(offset);
        context.DrawImage(piece.Image, source, place);
        if (pressed <= 0) return;
        var full = box.Translate(offset);
        using var _ = context.PushClip(new Rect(full.X, full.Bottom - full.Height * pressed, full.Width, full.Height * pressed));
        // The image is only the shape here, so what is pressed needs no second image.
        using var shape = context.PushOpacityMask(new ImageBrush(piece.Image) { Stretch = Stretch.Fill, SourceRect = new RelativeRect(source, RelativeUnit.Absolute) }, place);
        context.FillRectangle(_theme.Ink, place);
    }

    private void DrawShoulder(DrawingContext context, PadControl control, ControllerImages.Piece image, double pulled)
    {
        using var _ = Fade(context, control);
        var isTrigger = control is PadControl.LeftTrigger or PadControl.RightTrigger;
        var offset = new Vector(0, pulled * (isTrigger ? TriggerTravel : 4));
        var box = _art.Parts[(int)control];
        var isLeft = control is PadControl.LeftTrigger or PadControl.LeftBumper;
        // The whole half of the image, down to where the body covers it for certain.
        var half = new Rect(isLeft ? 0 : Sheet.Width / 2, Sheet.Y, Sheet.Width / 2, box.Bottom + 60 - Sheet.Y);
        DrawPiece(context, image, half, offset);
        if (pulled > 0.02)
        {
            using var clip = context.PushClip(new Rect(half.X, box.Bottom + 4 - (box.Height + 12) * pulled, half.Width, half.Height).Translate(offset));
            DrawPiece(context, image, half, offset, 1);
        }

        DrawLabel(context, ButtonGlyphs.Text(control, _type.Symbols)!, box.Center + offset, 14, pulled > 0.5 ? _theme.Background : _theme.Foreground);
    }

    private void DrawStick(DrawingContext context, PadControl control, Vector2 tilt)
    {
        using var _ = Fade(context, control);
        DrawPiece(context, _images.Parts, _art.Parts[(int)control], new Vector(tilt.X, tilt.Y) * StickTravel, IsDown(control) ? 1 : 0);
    }

    private void DrawDPad(DrawingContext context)
    {
        var box = _art.Parts[(int)PadControl.DPad];
        // Its arms can be chosen while the whole cannot.
        using var _ = context.PushOpacity(Clear is null || Clear.Contains(PadControl.DPad) || Clear.Contains(PadControl.DPadUp) ? 1 : Faded);
        DrawPiece(context, _images.Parts, box);
        (PadButtons Button, Point From, Point To)[] arms =
            [(PadButtons.Up, box.TopLeft, box.TopRight), (PadButtons.Down, box.BottomLeft, box.BottomRight), (PadButtons.Left, box.TopLeft, box.BottomLeft), (PadButtons.Right, box.TopRight, box.BottomRight)];
        foreach (var (button, from, to) in arms)
        {
            if ((_reading.Buttons & button) == 0) continue;
            using var arm = context.PushGeometryClip(new PolylineGeometry([box.Center, from, to], true));
            DrawPiece(context, _images.Parts, box, pressed: 1);
        }
    }

    private void DrawButton(DrawingContext context, PadControl control)
    {
        using var _ = Fade(context, control);
        var box = _art.Parts[(int)control];
        var isDown = IsDown(control);
        var center = box.Center + new Vector(0, isDown ? 2 : 0);
        if (isDown) context.DrawEllipse(Glow(), null, center, box.Width, box.Width);
        DrawPiece(context, _images.Parts, box, center - box.Center, isDown ? 1 : 0);
        var ink = SymbolInk(isDown);
        var symbol = ButtonGlyphs.Shape(control, _type.Symbols);
        if (symbol is null)
        {
            DrawLabel(context, ButtonGlyphs.Text(control, _type.Symbols) ?? "", center, box.Width * 0.5, ink);
            return;
        }

        // The symbols are drawn around (14, 14).
        var scale = box.Width * 0.029;
        using var placed = context.PushTransform(Matrix.CreateTranslation(-14, -14) * Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(center.X, center.Y));
        context.DrawGeometry(null, new Pen(new ImmutableSolidColorBrush(ink), 1.9, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), symbol);
    }

    private void DrawSmall(DrawingContext context, PadControl control)
    {
        using var _ = Fade(context, control);
        var box = _art.Parts[(int)control];
        var isDown = IsDown(control);
        DrawPiece(context, _images.Parts, box, pressed: isDown ? 1 : 0);
        if (_art.Marks == ControllerArt.MarkPlace.None) return;
        var isAbove = _art.Marks == ControllerArt.MarkPlace.Above;
        var height = isAbove ? 11 : box.Height * 0.62;
        var center = isAbove ? new Point(box.Center.X, box.Y - 4) : box.Center;
        ButtonGlyphs.Draw(context, control, center - new Vector(ButtonGlyphs.Width(control, height), height) / 2, height, _type.Symbols, isAbove ? _theme.Foreground : SymbolInk(isDown));
    }

    /// <summary>Some controllers have dark buttons on a light body, so their symbols are always light.</summary>
    private Color SymbolInk(bool isDown) =>
        isDown ? _theme.Background : _art.HasDarkButtons ? Shell.Theme.All[0].Foreground : _theme.Foreground;

    private static void DrawLabel(DrawingContext context, string text, Point center, double size, Color ink)
    {
        var label = OverlayPalette.Label(text, size, new ImmutableSolidColorBrush(ink));
        label.SetFontWeight(FontWeight.Bold);
        context.DrawText(label, center - new Vector(label.Width, label.Height) / 2);
    }

    private DrawingContext.PushedState Fade(DrawingContext context, PadControl control) =>
        context.PushOpacity(Clear is null || Clear.Contains(control) ? 1 : Faded);

    private bool IsDown(PadControl control) => (_reading.Buttons & control switch
    {
        PadControl.LeftStick => PadButtons.LeftStick,
        PadControl.RightStick => PadButtons.RightStick,
        _ => PadControls.ButtonOf(control),
    }) != 0;

    // An arrow on the edge of the cap for each direction, lit as far as the stick goes that way.
    private void DrawWays(DrawingContext context, PadControl stick, Vector2 tilt)
    {
        for (var i = 0; i < 4; i++)
        {
            var control = PadControls.FirstDirectionOf(stick) + i;
            using var _ = Fade(context, control);
            var amount = Math.Clamp(PadControls.DirectionOf(control) switch
            {
                Direction.Up => -tilt.Y,
                Direction.Down => tilt.Y,
                Direction.Left => -tilt.X,
                _ => tilt.X,
            }, 0, 1);
            var box = BoxOf(control);
            var turn = PadControls.DirectionOf(control) switch { Direction.Up => 0, Direction.Right => 90, Direction.Down => 180, _ => 270 };
            using var placed = context.PushTransform(Matrix.CreateRotation(turn * Math.PI / 180) * Matrix.CreateTranslation(box.Center.X + tilt.X * StickTravel, box.Center.Y + tilt.Y * StickTravel));
            // Every stick is dark, in the light theme too.
            var ink = new ImmutableSolidColorBrush(Shell.Theme.All[0].Foreground, 0.5 + 0.5 * amount);
            context.DrawGeometry(null, new Pen(ink, 2 + amount * 1.5, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), Arrow);
        }
    }

    private Rect BoxOf(PadControl control) => _art.BoxOf(control);

    private RadialGradientBrush Glow() => new()
    {
        GradientStops = { new GradientStop(_theme.Foreground, 0), new GradientStop(Color.FromArgb(0, _theme.Foreground.R, _theme.Foreground.G, _theme.Foreground.B), 1) },
        Opacity = 0.5,
    };
}
