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
internal sealed class PadView : Panel {
    /// <summary>Room above the sheet for the triggers.</summary>
    public const double Headroom = 8;

    public const double StickTravel = 9;
    private const double TriggerTravel = 5;
    private const double Faded = 0.22;
    private const double SmallestDetailed = 200;
    private const double LabelSize = 9.5;

    private static readonly Geometry Triangle = Geometry.Parse("M-3 1.8L0 -3L3 1.8Z");

    private static readonly Rect Sheet = new(
        0, -Headroom, ControllerArt.SheetWidth, ControllerArt.SheetHeight + Headroom
    );

    private readonly ControllerArt _art;
    private readonly ControllerImages _images;
    private readonly ControllerImages.Piece? _lightBar;
    private readonly Part _leftShoulder, _rightShoulder, _leftStick, _rightStick, _buttons;
    private readonly Panel _parts = new();
    private readonly Theme _theme;
    private readonly ControllerType _type;
    private PadState _reading;

    public PadView(ControllerType type, Theme theme, double width) {
        (_type, _theme, _art) = (type, theme, ControllerArt.Of(type));
        _images = ControllerImages.Of(type, theme, width < SmallestDetailed);
        _lightBar = ControllerImages.LightBarOf(type, theme);
        Width = width;
        Height = width * (ControllerArt.SheetHeight + Headroom) / ControllerArt.SheetWidth;
        _leftShoulder = new Part(
            this, c => DrawShoulders(c, PadControl.LeftTrigger, _reading.LeftTrigger, PadControl.LeftBumper)
        );
        _rightShoulder = new Part(
            this, c => DrawShoulders(c, PadControl.RightTrigger, _reading.RightTrigger, PadControl.RightBumper)
        );
        _leftStick = new Part(this, c => DrawStick(c, PadControl.LeftStick, _reading.LeftStick));
        _rightStick = new Part(this, c => DrawStick(c, PadControl.RightStick, _reading.RightStick));
        _buttons = new Part(this, DrawButtons);
        _parts.Children.AddRange(
            [
                _leftShoulder, _rightShoulder, new Part(this, DrawBody), _leftStick,
                _rightStick, _buttons
            ]
        );
        // Solid below, so what is behind the window does not show through a dimmed controller.
        Children.AddRange([new Part(this, DrawPaper), _parts]);
    }

    /// <summary>What the controller does now. Only a visible difference is drawn again.</summary>
    public PadState Reading {
        set {
            var next = value with {
                LeftStick = Rounded(value.LeftStick), RightStick = Rounded(value.RightStick),
                LeftTrigger = MathF.Round(value.LeftTrigger, 2), RightTrigger = MathF.Round(value.RightTrigger, 2)
            };
            if (next == _reading) return;
            var before = _reading;
            _reading = next;
            var changed = before.Buttons ^ next.Buttons;
            if (before.LeftTrigger != next.LeftTrigger || (changed & PadButtons.LeftBumper) != 0)
                _leftShoulder.InvalidateVisual();
            if (before.RightTrigger != next.RightTrigger || (changed & PadButtons.RightBumper) != 0)
                _rightShoulder.InvalidateVisual();
            if (before.LeftStick != next.LeftStick || (changed & PadButtons.LeftStick) != 0)
                _leftStick.InvalidateVisual();
            if (before.RightStick != next.RightStick || (changed & PadButtons.RightStick) != 0)
                _rightStick.InvalidateVisual();
            if (changed != 0) _buttons.InvalidateVisual();
        }
    }

    /// <summary>The controls to show clearly while the rest fades, or null for all of them.</summary>
    public IReadOnlyCollection<PadControl>? Clear { get; init; }

    /// <summary>Whether PadShift acts on the controller. The drawing dims while it does not.</summary>
    public bool IsAwake {
        get;
        init {
            field = value;
            _parts.Opacity = value ? 1 : 0.45;
        }
    } = true;

    private void DrawPaper(DrawingContext context) {
        if (IsAwake) return;
        foreach (var part in new[] { _images.Triggers, _images.Bumpers, _images.Body }) {
            var area = PlaceOf(part);
            using (context.PushOpacityMask(new ImageBrush(part.Image) { Stretch = Stretch.Fill }, area))
                context.FillRectangle(_theme.Paper, area);
        }
    }

    private void DrawBody(DrawingContext context) {
        DrawPiece(context, _images.Body, Sheet);
        // It goes out while PadShift rests.
        if (_lightBar is { } light && IsAwake) context.DrawImage(light.Lit, PlaceOf(light));
    }

    private void DrawShoulders(DrawingContext context, PadControl trigger, double pulled, PadControl bumper) {
        DrawShoulder(context, trigger, _images.Triggers, pulled);
        DrawShoulder(context, bumper, _images.Bumpers, IsDown(bumper) ? 1 : 0);
    }

    private void DrawButtons(DrawingContext context) {
        DrawDPad(context);
        DrawArms(context);
        foreach (var control in (ReadOnlySpan<PadControl>) [PadControl.A, PadControl.B, PadControl.X, PadControl.Y])
            DrawButton(context, control);
        DrawSmall(context, PadControl.View);
        DrawSmall(context, PadControl.Menu);
    }

    private static Rect PlaceOf(ControllerImages.Piece piece) {
        return new Rect(
            Sheet.X + piece.Area.X * Sheet.Width, Sheet.Y + piece.Area.Y * Sheet.Height, piece.Area.Width * Sheet.Width,
            piece.Area.Height * Sheet.Height
        );
    }

    private static Vector2 Rounded(Vector2 stick) {
        return new Vector2(MathF.Round(stick.X, 2), MathF.Round(stick.Y, 2));
    }

    /// <summary>Draws one piece of an image, moved, and covered with ink as far as it is pressed.</summary>
    /// <param name="pressed">From 0 to 1. Fills from the bottom.</param>
    private void DrawPiece(
        DrawingContext context,
        ControllerImages.Piece piece,
        Rect box,
        Vector offset = default,
        double pressed = 0
    ) {
        var whole = PlaceOf(piece);
        var shown = box.Intersect(whole);
        if (shown.Width <= 0 || shown.Height <= 0) return;
        var scale = piece.Image.Size.Width / whole.Width;
        var source = new Rect(
            (shown.X - whole.X) * scale, (shown.Y - whole.Y) * scale, shown.Width * scale, shown.Height * scale
        );
        var place = shown.Translate(offset);
        context.DrawImage(piece.Image, source, place);
        if (pressed <= 0) return;
        var full = box.Translate(offset);
        using var _ = context.PushClip(
            new Rect(full.X, full.Bottom - full.Height * pressed, full.Width, full.Height * pressed)
        );
        context.DrawImage(piece.Lit, source, place);
    }

    private void DrawShoulder(DrawingContext context, PadControl control, ControllerImages.Piece image, double pulled) {
        using var _ = Fade(context, control);
        var isTrigger = control is PadControl.LeftTrigger or PadControl.RightTrigger;
        var offset = new Vector(0, pulled * (isTrigger ? TriggerTravel : 4));
        var box = _art.Parts[(int) control];
        var isLeft = control is PadControl.LeftTrigger or PadControl.LeftBumper;
        // The whole half of the image, down to where the body covers it for certain.
        var half = new Rect(isLeft ? 0 : Sheet.Width / 2, Sheet.Y, Sheet.Width / 2, box.Bottom + 60 - Sheet.Y);
        DrawPiece(context, image, half, offset);
        if (pulled > 0.02) {
            using var clip = context.PushClip(
                new Rect(half.X, box.Bottom + 4 - (box.Height + 12) * pulled, half.Width, half.Height).Translate(offset)
            );
            DrawPiece(context, image, half, offset, 1);
        }

        DrawLabel(
            context, ButtonGlyphs.Text(control, _type.Symbols)!, box.Center + offset, LabelSize,
            pulled > 0.5 ? _theme.Background : _theme.Foreground
        );
    }

    private void DrawStick(DrawingContext context, PadControl control, Vector2 tilt) {
        using var _ = Fade(context, control);
        DrawPiece(
            context, _images.Parts, _art.Parts[(int) control], new Vector(tilt.X, tilt.Y) * StickTravel,
            IsDown(control) ? 1 : 0
        );
    }

    private void DrawDPad(DrawingContext context) {
        var box = _art.Parts[(int) PadControl.DPad];
        // Its arms can be chosen while the whole cannot.
        using var _ = context.PushOpacity(
            Clear is null || Clear.Contains(PadControl.DPad) || Clear.Contains(PadControl.DPadUp) ? 1 : Faded
        );
        DrawPiece(context, _images.Parts, box);
        (PadButtons Button, Point From, Point To)[] arms = [
            (PadButtons.Up, box.TopLeft, box.TopRight), (PadButtons.Down, box.BottomLeft, box.BottomRight),
            (PadButtons.Left, box.TopLeft, box.BottomLeft), (PadButtons.Right, box.TopRight, box.BottomRight)
        ];
        foreach (var (button, from, to) in arms) {
            if ((_reading.Buttons & button) == 0) continue;
            using var arm = context.PushGeometryClip(new PolylineGeometry([box.Center, from, to], true));
            DrawPiece(context, _images.Parts, box, pressed: 1);
        }
    }

    // A small arrow on each arm.
    private void DrawArms(DrawingContext context) {
        foreach (var control in ControlMap.SameKind(PadControl.DPadUp)) {
            var turn = PadControls.DirectionOf(control) switch {
                Direction.Up => 0, Direction.Right => 90, Direction.Down => 180, _ => 270
            };
            using var placed = context.PushTransform(
                Matrix.CreateRotation(turn * Math.PI / 180) *
                Matrix.CreateTranslation(BoxOf(control).Center - default(Point))
            );
            context.DrawGeometry(
                null, new Pen(new ImmutableSolidColorBrush(SymbolInk(IsDown(control)), 0.8), 1.1,
                    lineJoin: PenLineJoin.Round), Triangle
            );
        }
    }

    private void DrawButton(DrawingContext context, PadControl control) {
        using var _ = Fade(context, control);
        var box = _art.Parts[(int) control];
        var isDown = IsDown(control);
        var center = box.Center + new Vector(0, isDown ? 2 : 0);
        if (isDown) context.DrawEllipse(Glow(), null, center, box.Width, box.Width);
        DrawPiece(context, _images.Parts, box, center - box.Center, isDown ? 1 : 0);
        DrawFaceSymbol(context, control, _type, box.Translate(center - box.Center), SymbolInk(isDown));
    }

    /// <summary>Draws the symbol of a button in another color, over a picture of the controller.</summary>
    public static void DrawSymbol(
        DrawingContext context,
        PadControl control,
        ControllerType type,
        ControllerArt art,
        Color ink
    ) {
        if (PadControls.IsDirection(control)) return;
        var box = art.BoxOf(control);
        if (control is PadControl.A or PadControl.B or PadControl.X or PadControl.Y)
            DrawFaceSymbol(context, control, type, box, ink);
        else if (control is not (PadControl.View or PadControl.Menu))
            DrawLabel(context, ButtonGlyphs.Text(control, type.Symbols) ?? "", box.Center, LabelSize, ink);
        else if (art.Marks == ControllerArt.MarkPlace.Inside) {
            var height = box.Height * 0.62;
            ButtonGlyphs.Draw(
                context, control, box.Center - new Vector(ButtonGlyphs.Width(control, height), height) / 2, height,
                type.Symbols, ink
            );
        }
    }

    private static void DrawFaceSymbol(
        DrawingContext context,
        PadControl control,
        ControllerType type,
        Rect box,
        Color ink
    ) {
        var center = box.Center;
        var symbol = ButtonGlyphs.Shape(control, type.Symbols);
        if (symbol is null) {
            DrawLabel(context, ButtonGlyphs.Text(control, type.Symbols) ?? "", center, box.Width * 0.42, ink);
            return;
        }

        // The symbols are drawn around (14, 14).
        var scale = box.Width * 0.026;
        using var placed = context.PushTransform(
            Matrix.CreateTranslation(-14, -14) * Matrix.CreateScale(scale, scale) *
            Matrix.CreateTranslation(center.X, center.Y)
        );
        context.DrawGeometry(
            null,
            new Pen(new ImmutableSolidColorBrush(ink), 1.6, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round),
            symbol
        );
    }

    private void DrawSmall(DrawingContext context, PadControl control) {
        using var _ = Fade(context, control);
        var box = _art.Parts[(int) control];
        var isDown = IsDown(control);
        DrawPiece(context, _images.Parts, box, pressed: isDown ? 1 : 0);
        if (_art.Marks == ControllerArt.MarkPlace.None) return;
        var isAbove = _art.Marks == ControllerArt.MarkPlace.Above;
        var height = isAbove ? 11 : box.Height * 0.62;
        var center = isAbove ? new Point(box.Center.X, box.Y - 4) : box.Center;
        ButtonGlyphs.Draw(
            context, control, center - new Vector(ButtonGlyphs.Width(control, height), height) / 2, height,
            _type.Symbols, isAbove ? _theme.Foreground : SymbolInk(isDown)
        );
    }

    /// <summary>Some controllers have dark buttons on a light body, so their symbols are always light.</summary>
    private Color SymbolInk(bool isDown) {
        return isDown ? _theme.Background : _art.HasDarkButtons ? Shell.Theme.All[0].Foreground : _theme.Foreground;
    }

    private static void DrawLabel(DrawingContext context, string text, Point center, double size, Color ink) {
        var label = OverlayPalette.Strong(text, size, new ImmutableSolidColorBrush(ink));
        context.DrawText(label, center - new Vector(label.Width, label.Height) / 2);
    }

    private DrawingContext.PushedState Fade(DrawingContext context, PadControl control) {
        return context.PushOpacity(Clear is null || Clear.Contains(control) ? 1 : Faded);
    }

    private bool IsDown(PadControl control) {
        return (_reading.Buttons & control switch {
            PadControl.LeftStick => PadButtons.LeftStick,
            PadControl.RightStick => PadButtons.RightStick,
            _ => PadControls.ButtonOf(control)
        }) != 0;
    }

    private Rect BoxOf(PadControl control) {
        return _art.BoxOf(control);
    }

    private RadialGradientBrush Glow() {
        return new RadialGradientBrush {
            GradientStops = {
                new GradientStop(_theme.Foreground, 0),
                new GradientStop(Color.FromArgb(0, _theme.Foreground.R, _theme.Foreground.G, _theme.Foreground.B), 1)
            },
            Opacity = 0.5
        };
    }

    /// <summary>
    ///     What moves together. Without the graphics card every pixel drawn again costs, so a stick must not draw the
    ///     whole controller again.
    /// </summary>
    private sealed class Part : Control {
        private readonly Action<DrawingContext> _draw;
        private readonly PadView _pad;

        public Part(PadView pad, Action<DrawingContext> draw) {
            (_pad, _draw) = (pad, draw);
            // Anything better than low makes a set of smaller pictures again for every frame. Shown at about half their
            // size or larger, they look the same without it. A small controller is still, so it can have it.
            RenderOptions.SetBitmapInterpolationMode(
                this, pad.Width >= SmallestDetailed * 3 ? BitmapInterpolationMode.LowQuality
                    : BitmapInterpolationMode.MediumQuality
            );
        }

        public override void Render(DrawingContext context) {
            var scale = _pad.Width / ControllerArt.SheetWidth;
            using var place =
                context.PushTransform(Matrix.CreateTranslation(0, Headroom) * Matrix.CreateScale(scale, scale));
            _draw(context);
        }
    }
}
