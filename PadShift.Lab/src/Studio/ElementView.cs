using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using PadShift.Core.Input;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;
using Vector = Avalonia.Vector;

namespace PadShift.Lab.Studio;

/// <summary>Draws one piece of a design, and changes its look while it is selected or pressed.</summary>
internal sealed class ElementView : Panel {
    private readonly Element _element;
    private readonly PadView? _pad;
    private readonly Glide _pressed;
    private readonly Glide _selected;
    private readonly Shape? _shape;
    private readonly TextBlock? _text;
    private readonly Theme _theme;
    private readonly PadControl? _button;
    private bool _isDown;
    private Vector _offset;

    /// <param name="type">The controller that is shown, for a piece that draws it.</param>
    /// <param name="scale">How many pixels one step of the sheet has at most.</param>
    public ElementView(
        Element element, Design design, StudioHost studio, Theme theme, ControllerType type, double scale
    ) {
        (_element, _theme, _button) = (element, theme, LiveValue.ButtonOf(element.PressedBy));
        (Width, Height, IsHitTestVisible) = (element.Width, element.Height, false);
        RenderTransformOrigin = RelativePoint.Center;
        var pace = TimeSpan.FromMilliseconds(Math.Max(1, element.Pace / 3.0));
        _selected = new Glide(this, 0, Show, pace);
        _pressed = new Glide(this, 0, Show, pace);
        Control? content = element.Kind switch {
            ElementKind.Text => _text = new TextBlock {
                Text = element.Text, FontSize = element.Size, TextWrapping = TextWrapping.Wrap,
                FontWeight = element.IsBold ? FontWeight.Bold : FontWeight.Normal,
                VerticalAlignment = VerticalAlignment.Center, TextAlignment = element.Align switch {
                    Side.Middle => TextAlignment.Center, Side.Right => TextAlignment.Right, _ => TextAlignment.Left
                }
            },
            ElementKind.Icon => new IconView(
                ActionIcons.PathOf(element.Icon ?? ""), Math.Min(element.Width, element.Height)
            ),
            ElementKind.Controller => _pad = new PadView(type, theme, element.Width) {
                VerticalAlignment = VerticalAlignment.Top
            },
            ElementKind.Picture => BuildPicture(design, studio, scale),
            _ => _shape = new Shape(element)
        };
        if (_text is not null && studio.Fonts.Of(element.Font, design) is { } font) _text.FontFamily = font;
        if (content is not null) Children.Add(content);
        Show();
    }

    public void Select(bool isSelected, bool isStill) {
        _selected.To(isSelected ? 1 : 0, isStill);
    }

    public void Press(bool isPressed, bool isStill) {
        if (_isDown == isPressed) return;
        _isDown = isPressed;
        _pressed.To(isPressed ? 1 : 0, isStill);
    }

    public string Text {
        set {
            if (_text is not null) _text.Text = value;
        }
    }

    /// <summary>Follows the controller. Allocates nothing while nothing changes.</summary>
    public void Live(in PadState reading, Battery? battery, bool isStill) {
        if (_pad is not null) _pad.Reading = reading;
        if (_button is { } button) Press(LiveValue.IsDown(button, reading), isStill);
        if (_element.Value is { } value && _shape is not null) _shape.Fill = Math.Round(
            LiveValue.Of(value, reading, battery), 3
        );
        if (_element.Follows is null) return;
        var stick = _element.Follows == "LeftStick" ? reading.LeftStick : reading.RightStick;
        // Up is positive on the controller and negative on the screen.
        var offset = new Vector(Math.Round(stick.X * _element.Reach, 1), Math.Round(-stick.Y * _element.Reach, 1));
        if (offset == _offset) return;
        _offset = offset;
        Show();
    }

    private Control? BuildPicture(Design design, StudioHost studio, double scale) {
        if (design.PathOf(_element.File) is not { } path) return null;
        var picture = path.EndsWith(".gif", StringComparison.OrdinalIgnoreCase)
            ? new MovingPicture(path)
            : new Image { Source = studio.Pictures.Of(path, (int) Math.Ceiling(_element.Width * scale)) };
        picture.Stretch = Stretch.UniformToFill;
        return new Border { CornerRadius = new CornerRadius(_element.Round), ClipToBounds = true, Child = picture };
    }

    private void Show() {
        var (selected, pressed) = (_element.Selected ?? Change.None, _element.Pressed ?? Change.None);
        Opacity = Between(_element.Opacity, selected.Opacity, pressed.Opacity) / 100;
        var scale = Between(100, selected.Scale, pressed.Scale) / 100;
        var turn = Between(0, selected.Turn, pressed.Turn) * Math.PI / 180;
        var (x, y) = (
            Between(0, selected.Right, pressed.Right) + _offset.X, Between(0, selected.Down, pressed.Down) + _offset.Y
        );
        RenderTransform = new ImmutableTransform(
            Matrix.CreateScale(scale, scale) * Matrix.CreateRotation(turn) * Matrix.CreateTranslation(x, y)
        );
        var color = Mix(_element.Color, selected.Color, pressed.Color);
        if (_text is not null) _text.Foreground = color;
        TextElement.SetForeground(this, color);
        if (_shape is null) return;
        (_shape.Color, _shape.LineColor) = (color, Mix(_element.LineColor, selected.LineColor, pressed.LineColor));
        _shape.InvalidateVisual();
    }

    private double Between(double usual, int? selected, int? pressed) {
        var value = double.Lerp(usual, selected ?? usual, _selected.Value);
        return double.Lerp(value, pressed ?? value, _pressed.Value);
    }

    private ImmutableSolidColorBrush Mix(string usual, string? selected, string? pressed) {
        var color = Paint.Of(usual, _theme);
        if (selected is not null) color = Blend(color, Paint.Of(selected, _theme), _selected.Value);
        if (pressed is not null) color = Blend(color, Paint.Of(pressed, _theme), _pressed.Value);
        return new ImmutableSolidColorBrush(color);
    }

    private static Color Blend(Color from, Color to, double part) {
        // One that cannot be seen has no color of its own, or it would pass through gray.
        if (from.A == 0) from = Color.FromArgb(0, to.R, to.G, to.B);
        if (to.A == 0) to = Color.FromArgb(0, from.R, from.G, from.B);
        var mixed = Vector4.Lerp(
            new Vector4(from.R, from.G, from.B, from.A), new Vector4(to.R, to.G, to.B, to.A), (float) part
        );
        return Color.FromArgb((byte) mixed.W, (byte) mixed.X, (byte) mixed.Y, (byte) mixed.Z);
    }

    /// <summary>A box, a circle, or a bar.</summary>
    private sealed class Shape(Element element) : Control {
        public IBrush? Color { get; set; }
        public IBrush? LineColor { get; set; }

        public double Fill {
            get;
            set {
                if (field == value) return;
                field = value;
                InvalidateVisual();
            }
        } = 0.6;

        public override void Render(DrawingContext context) {
            var whole = new Rect(Bounds.Size);
            var pen = element.Line > 0 && element.Kind != ElementKind.Bar ? new Pen(LineColor, element.Line) : null;
            var box = whole.Deflate(pen is null ? 0 : element.Line / 2.0);
            if (element.Kind == ElementKind.Circle) {
                context.DrawEllipse(Color, pen, box.Center, box.Width / 2, box.Height / 2);
                return;
            }

            var round = Math.Min(element.Round, Math.Min(box.Width, box.Height) / 2);
            if (element.Kind != ElementKind.Bar) {
                context.DrawRectangle(Color, pen, new RoundedRect(box, round));
                return;
            }

            context.DrawRectangle(LineColor, null, new RoundedRect(whole, round));
            // Along its longer side, a tall one from the bottom.
            var part = whole.Width >= whole.Height
                ? whole.WithWidth(whole.Width * Fill)
                : new Rect(0, whole.Height * (1 - Fill), whole.Width, whole.Height * Fill);
            using var _ = context.PushClip(new RoundedRect(whole, round));
            context.DrawRectangle(
                Color, null, new RoundedRect(part, Math.Min(round, Math.Min(part.Width, part.Height) / 2))
            );
        }
    }

    /// <summary>Plays only while it can be seen, and keeps still when the user wants stillness.</summary>
    private sealed class MovingPicture : Image {
        private readonly string _path;
        private readonly DispatcherTimer _timer = new();
        private Animation? _animation;

        public MovingPicture(string path) {
            _path = path;
            _timer.Tick += (_, _) => {
                if (_animation is null || !IsEffectivelyVisible) return;
                _animation.Next();
                _timer.Interval = _animation.Length;
                InvalidateVisual();
            };
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) {
            base.OnAttachedToVisualTree(e);
            try {
                _animation = Animation.Open(_path);
            } catch (Exception problem) when (problem is IOException or UnauthorizedAccessException) {
                return;
            }

            if (_animation is null) return;
            Source = _animation.Image;
            if (TopLevel.GetTopLevel(this) is AppWindow { PrefersStillness: true }) return;
            _timer.Interval = _animation.Length;
            _timer.Start();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) {
            base.OnDetachedFromVisualTree(e);
            _timer.Stop();
            Source = null;
            _animation?.Dispose();
            _animation = null;
        }
    }
}
