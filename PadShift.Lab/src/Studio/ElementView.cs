using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using PadShift.Core.Input;
using PadShift.Core.Settings;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;
using Path = Avalonia.Controls.Shapes.Path;
using Vector = Avalonia.Vector;

namespace PadShift.Lab.Studio;

/// <summary>Draws one piece of a design, and changes its look while it is selected or pressed.</summary>
internal sealed class ElementView : Panel {
    // From this size on.
    private const int Heading = 30;

    private readonly Element _element;
    private readonly PadView? _pad;
    private readonly Glide _pressed;
    private readonly Glide _selected;
    private readonly Shape? _shape;
    private readonly List<GlyphView> _symbols = [];
    private readonly List<Path> _bareSymbols = [];
    private readonly Change _on;
    private readonly ResponsePlot? _curve;
    private readonly Theme _theme;
    private readonly PadControl? _button;
    private readonly FontFamily _font;
    private readonly ButtonSymbols _shapes;
    private bool _isDown, _isSelected;
    private string? _written;
    private Vector _offset;

    /// <param name="scale">How many pixels one step of the sheet has at most.</param>
    /// <param name="allowed">The buttons that can be selected now on a controller, or null for all.</param>
    public ElementView(
        AppWindow app, Element element, Design design, Theme theme, double scale,
        IReadOnlyCollection<PadControl>? allowed
    ) {
        element = design.Colored(element);
        var type = app.Library.Shown;
        (_element, _theme, _button, _shapes) = (element, theme, LiveValue.ButtonOf(element.Button), type.Symbols);
        _on = LiveValue.IsSo(element.While, app) ? element.On ?? Change.None : Change.None;
        (Width, Height, IsHitTestVisible) = (element.Width, element.Height, false);
        RenderTransformOrigin = RelativePoint.Center;
        var pace = TimeSpan.FromMilliseconds(Math.Max(1, element.Pace / 3.0));
        _selected = new Glide(this, 0, Show, pace);
        _pressed = new Glide(this, 0, Show, pace);
        var settings = app.Library.Current.Settings;
        Control? content = element.Kind switch {
            ElementKind.Text => null,
            ElementKind.Icon => new IconView(
                ActionIcons.PathOf(element.Icon ?? ""), Math.Min(element.Width, element.Height)
            ),
            ElementKind.Controller => _pad = new PadView(type, theme, element.Width) {
                VerticalAlignment = VerticalAlignment.Top, Clear = allowed,
                IsAwake = !element.IsUsed || PadSpots.IsAwake(app)
            },
            ElementKind.Picture => BuildPicture(design, app.Studio, scale),
            ElementKind.Slider => Slider = BuildSlider(settings),
            ElementKind.Curve => _curve = new ResponsePlot(settings) { Width = element.Width, Height = element.Height },
            // Filled from outside, since their content can be pressed.
            ElementKind.Ways or ElementKind.Hints => new Panel(),
            _ => _shape = new Shape(element, ShadowOf(element, theme))
        };
        _font = app.Studio.Fonts.Of(element.Font, design) ?? app.FontFamily;
        if (content is not null) Children.Add(content);
        else Text = element.Text ?? "";
        Show();
    }

    /// <summary>Called with what happened to it, see <see cref="LiveValue.Events" />.</summary>
    public Action<string>? Happened { private get; set; }

    /// <summary>Where a motion has it now.</summary>
    public Pose Pose {
        private get;
        set {
            if (field == value) return;
            field = value;
            Place();
        }
    } = Pose.Rest;

    /// <summary>What changes the setting, when this is a slider.</summary>
    public ValueSlider? Slider { get; }

    public void Select(bool isSelected, bool isStill) {
        if (_isSelected == isSelected) return;
        _isSelected = isSelected;
        _selected.To(isSelected ? 1 : 0, isStill);
        if (isSelected) Happened?.Invoke(LiveValue.Chosen);
    }

    public void Press(bool isPressed, bool isStill) {
        if (_isDown == isPressed) return;
        _isDown = isPressed;
        _pressed.To(isPressed ? 1 : 0, isStill);
        if (isPressed) Happened?.Invoke(LiveValue.Pressed);
    }

    /// <summary>What a text says now. <see cref="ButtonTexts.Symbol" /> in it is drawn as the button.</summary>
    public string Text {
        set {
            if (_element.Kind != ElementKind.Text || value == _written) return;
            _written = value;
            Children.Clear();
            _symbols.Clear();
            _bareSymbols.Clear();
            Children.Add(
                value.Contains(ButtonTexts.Symbol) ? BuildLine(value.Split(ButtonTexts.Symbol)) : Write(value)
            );
            Show();
        }
    }

    /// <summary>How wide its text is, also before it is on a page.</summary>
    public double WidthOfText() {
        Children[0].Measure(Size.Infinity);
        return Children[0].DesiredSize.Width;
    }

    /// <summary>Shows something that can be pressed by itself.</summary>
    public void Fill(Control content) {
        Children.Clear();
        Children.Add(content);
        IsHitTestVisible = true;
    }

    /// <summary>The button that a symbol in the text stands for.</summary>
    public PadControl? SymbolOf { private get; set; }

    private StackPanel BuildLine(string[] parts) {
        // Large letters need a smaller symbol beside them, or it looks heavier than they do.
        var height = Math.Min(_element.Size * 1.07, 8 + _element.Size * 0.6);
        var line = new StackPanel {
            Orientation = Orientation.Horizontal, Spacing = Math.Min(16, _element.Size * 0.53),
            VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = _element.Align switch {
                Side.Middle => HorizontalAlignment.Center, Side.Right => HorizontalAlignment.Right,
                _ => HorizontalAlignment.Left
            }
        };
        for (var i = 0; i < parts.Length; i++) {
            if (i > 0 && SymbolOf is { } button) {
                line.Children.Add(BuildSymbol(button, height));
            }

            if (parts[i].Trim() is not { Length: > 0 } words) continue;
            var text = Write(words);
            (text.TextWrapping, text.TextTrimming, text.MaxWidth) = (
                TextWrapping.NoWrap, TextTrimming.CharacterEllipsis, Math.Max(1, _element.Width - 2 * height)
            );
            line.Children.Add(text);
        }

        return line;
    }

    // In a heading the bare shape of a button that has one, and otherwise what is written on it.
    private Control BuildSymbol(PadControl button, double height) {
        if (_element.Size >= Heading && ButtonGlyphs.Shape(button, _shapes) is { } shape) {
            var bare = new Path {
                Data = shape, StrokeThickness = 4, Height = height, Stretch = Stretch.Uniform,
                StrokeJoin = PenLineJoin.Round, StrokeLineCap = PenLineCap.Round
            };
            _bareSymbols.Add(bare);
            return bare;
        }

        var glyph = new GlyphView(button, _shapes, height);
        _symbols.Add(glyph);
        return glyph;
    }

    private TextBlock Write(string words) {
        var text = new TextBlock {
            Text = words, FontSize = _element.Size, TextWrapping = TextWrapping.Wrap,
            FontWeight = _element.IsBold ? FontWeight.SemiBold : FontWeight.Normal,
            VerticalAlignment = VerticalAlignment.Center, TextAlignment = _element.Align switch {
                Side.Middle => TextAlignment.Center, Side.Right => TextAlignment.Right, _ => TextAlignment.Left
            }
        };
        text.FontFamily = _font;
        return text;
    }

    private ValueSlider? BuildSlider(LabSettings settings) {
        if (ParameterCatalog.Find(_element.Setting ?? "") is not { } parameter) return null;
        var isPercent = FeelWidget.Values.Any(v => v.Id == parameter.Id && v.IsPercent);
        return new ValueSlider(parameter, parameter.Get(settings), isPercent)
            { Width = _element.Width, Height = _element.Height };
    }

    /// <summary>Follows the controller. Allocates nothing while nothing changes.</summary>
    public void Live(in PadState reading, Battery? battery, bool isStill) {
        if (_pad is not null) _pad.Reading = reading;
        if (_curve is not null) _curve.Tilt = reading.LeftStick.Length();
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
        Place();
    }

    private Control? BuildPicture(Design design, StudioHost studio, double scale) {
        if (design.PathOf(_element.File) is not { } path) return null;
        var picture = path.EndsWith(".gif", StringComparison.OrdinalIgnoreCase)
            ? new MovingPicture(path)
            : new Image { Source = studio.Pictures.Of(path, (int) Math.Ceiling(_element.Width * scale)) };
        picture.Stretch = Stretch.UniformToFill;
        var shown = new Border {
            CornerRadius = new CornerRadius(_element.Round), ClipToBounds = true, Child = picture
        };
        return _element.Shadow is null
            ? shown
            : new Border { CornerRadius = shown.CornerRadius, BoxShadow = ShadowOf(_element, _theme), Child = shown };
    }

    private void Place() {
        var (selected, pressed) = (_element.Selected ?? Change.None, _element.Pressed ?? Change.None);
        Opacity = Between(_on.Opacity ?? _element.Opacity, selected.Opacity, pressed.Opacity) / 100 * Pose.Opacity;
        var scale = Between(_on.Scale ?? 100, selected.Scale, pressed.Scale) / 100 * Pose.Scale;
        var turn = (Between(_on.Turn ?? 0, selected.Turn, pressed.Turn) + Pose.Turn) * Math.PI / 180;
        var (x, y) = (
            Between(_on.Right ?? 0, selected.Right, pressed.Right) + _offset.X + Pose.Right,
            Between(_on.Down ?? 0, selected.Down, pressed.Down) + _offset.Y + Pose.Down
        );
        RenderTransform = new ImmutableTransform(
            Matrix.CreateScale(scale, scale) * Matrix.CreateRotation(turn) * Matrix.CreateTranslation(x, y)
        );
    }

    private void Show() {
        Place();
        var (selected, pressed) = (_element.Selected ?? Change.None, _element.Pressed ?? Change.None);
        var color = Mix(_on.Color ?? _element.Color, selected.Color, pressed.Color);
        IBrush brush = new ImmutableSolidColorBrush(color);
        if (_element.Blend is { } blend) brush = Blended(
            color, Mix(_on.Color ?? blend, selected.Color, pressed.Color), _element.BlendTurn
        );
        TextElement.SetForeground(this, brush);
        var line = Mix(_on.LineColor ?? _element.LineColor, selected.LineColor, pressed.LineColor);
        // Without a color of its own, a symbol has that of the text.
        var symbolBrush = line.A == 0 ? brush : new ImmutableSolidColorBrush(line);
        foreach (var symbol in _symbols) TextElement.SetForeground(symbol, symbolBrush);
        foreach (var bare in _bareSymbols) bare.Stroke = symbolBrush;
        if (_shape is null) return;
        (_shape.Color, _shape.LineColor) = (brush, new ImmutableSolidColorBrush(line));
        _shape.InvalidateVisual();
    }

    private double Between(double usual, int? selected, int? pressed) {
        var value = double.Lerp(usual, selected ?? usual, _selected.Value);
        return double.Lerp(value, pressed ?? value, _pressed.Value);
    }

    private static BoxShadows ShadowOf(Element element, Theme theme) {
        return element.Shadow is not { } color
            ? default
            : new BoxShadows(
                new BoxShadow {
                    Color = Paint.Of(color, theme), Blur = element.ShadowSize, OffsetY = element.ShadowDown
                }
            );
    }

    private static ImmutableLinearGradientBrush Blended(Color from, Color to, int turn) {
        // One that cannot be seen has no color of its own, or it would pass through gray.
        if (from.A == 0) from = Color.FromArgb(0, to.R, to.G, to.B);
        if (to.A == 0) to = Color.FromArgb(0, from.R, from.G, from.B);
        var way = new Vector(Math.Cos(turn * Math.PI / 180), Math.Sin(turn * Math.PI / 180)) / 2;
        // To the edge also at an angle, where the way to a corner is longer.
        way /= Math.Max(Math.Abs(way.X), Math.Abs(way.Y)) * 2;
        return new ImmutableLinearGradientBrush(
            [new ImmutableGradientStop(0, from), new ImmutableGradientStop(1, to)],
            startPoint: new RelativePoint(0.5 - way.X, 0.5 - way.Y, RelativeUnit.Relative),
            endPoint: new RelativePoint(0.5 + way.X, 0.5 + way.Y, RelativeUnit.Relative)
        );
    }

    private Color Mix(string usual, string? selected, string? pressed) {
        var color = Paint.Of(usual, _theme);
        if (selected is not null) color = Blend(color, Paint.Of(selected, _theme), _selected.Value);
        if (pressed is not null) color = Blend(color, Paint.Of(pressed, _theme), _pressed.Value);
        return color;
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
    private sealed class Shape(Element element, BoxShadows shadow) : Control {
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
                if (shadow.Count > 0) context.DrawRectangle(
                    Brushes.Transparent, null, new RoundedRect(whole, whole.Width / 2, whole.Height / 2), shadow
                );
                context.DrawEllipse(Color, pen, box.Center, box.Width / 2, box.Height / 2);
                return;
            }

            var round = Math.Min(element.Round, Math.Min(box.Width, box.Height) / 2);
            if (element.Kind != ElementKind.Bar) {
                context.DrawRectangle(Color, pen, new RoundedRect(box, round), shadow);
                return;
            }

            context.DrawRectangle(LineColor, null, new RoundedRect(whole, round), shadow);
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
