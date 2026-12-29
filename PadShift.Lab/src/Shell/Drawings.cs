using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using PadShift.Core.Input;
using PadShift.Lab.Overlay;

namespace PadShift.Lab.Shell;

/// <summary>A line drawing in the color of the text around it.</summary>
internal sealed class IconView : Control {
    private const double DrawnSize = 24;
    private readonly Geometry _shape;
    private readonly Geometry? _solid;
    private readonly double _weight, _size;

    static IconView() {
        AffectsRender<IconView>(TextElement.ForegroundProperty);
    }

    /// <param name="solid">The part that is filled, if any.</param>
    public IconView(string path, double size, double weight = 1.55, string? solid = null) {
        (_shape, _solid, _weight, _size) = (
            Geometry.Parse(path), solid is null ? null : Geometry.Parse(solid), weight, size
        );
        Width = Height = size;
    }

    // It stands beside text, and grows with it.
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);
        if (change.Property == TextScale.FactorProperty) Width = Height = _size * TextScale.Of(this);
    }

    public override void Render(DrawingContext context) {
        var ink = TextElement.GetForeground(this);
        using var _ = context.PushTransform(Matrix.CreateScale(Width / DrawnSize, Height / DrawnSize));
        context.DrawGeometry(
            null, new Pen(ink, _weight, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), _shape
        );
        if (_solid is not null) context.DrawGeometry(ink, new Pen(ink, _weight, lineJoin: PenLineJoin.Round), _solid);
    }
}

/// <summary>A controller button in the color of the text around it.</summary>
internal sealed class GlyphView : Control {
    private readonly PadControl _control;
    private readonly ButtonSymbols _symbols;
    private readonly double _height;

    static GlyphView() {
        AffectsRender<GlyphView>(TextElement.ForegroundProperty);
    }

    public GlyphView(PadControl control, ButtonSymbols symbols, double height) {
        (_control, _symbols, _height) = (control, symbols, height);
        Height = height;
        Width = ButtonGlyphs.Width(control, height);
    }

    // It stands beside text, and grows with it.
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);
        if (change.Property != TextScale.FactorProperty) return;
        Height = _height * TextScale.Of(this);
        Width = ButtonGlyphs.Width(_control, Height);
    }

    public override void Render(DrawingContext context) {
        ButtonGlyphs.Draw(
            context, _control, default, Height, _symbols, (TextElement.GetForeground(this) as ISolidColorBrush)?.Color
        );
    }
}

internal static class Icons {
    // On whole pixels at the size of the window buttons, or they turn gray.
    public const string Minimize = "M6 12.667H18";
    public const string Maximize = "M6 6H18V18H6Z";

    public const string Window =
        "M4 6.5A2 2 0 0 1 6 4.5H18A2 2 0 0 1 20 6.5V17.5A2 2 0 0 1 18 19.5H6A2 2 0 0 1 4 17.5ZM4 9H20";

    public const string Power = "M12 3.5V11.5M7.2 6.6A7.5 7.5 0 1 0 16.8 6.6";
    public const string Restore = "M6 8.667H15.333V18H6ZM8.667 8.667V6H18V15.333H15.333";
    public const string CloseWindow = "M5.5 5.5L18.5 18.5M18.5 5.5L5.5 18.5";
    public const string Cursor = "M5 4L19.5 10.8L13.2 13L10.8 19.5Z";
    public const string Magnetic = "M4.5 4H9.5V12.5A2.5 2.5 0 0 0 14.5 12.5V4H19.5V12.5A7.5 7.5 0 0 1 4.5 12.5Z";
    public const string MagneticSolid = "M4.5 4H9.5V7.5H4.5ZM14.5 4H19.5V7.5H14.5Z";
    public const string Hybrid = "M9 16H6.5V11.5H2V6.5H6.5V2H11.5V6.5H16V9";
    public const string HybridSolid = "M12.5 12.5L21.5 16L17.6 17.6L16 21.5Z";
    public const string Apps = ActionIcons.Apps;
    public const string Slowdown = ActionIcons.Slowdown;
    public const string Tune = ActionIcons.Tune;
    public const string Tick = "M4 12L10 18L20 6";
    public const string Add = "M12 4V20M4 12H20";
    public const string Again = "M19.5 12A7.5 7.5 0 1 1 17 6.4M17.5 2.8V7H13.3";
    public const string Download = "M12 3.5V15M7 10L12 15L17 10M5 20H19";
    public const string Rename = "M4 20L5 15L16 4L20 8L9 19ZM13 7L17 11";
    public const string Delete = "M4 7H20M9 7V4H15V7M6 7L7 21H17L18 7M10 11V17M14 11V17";
    public const string Share = "M12 15V3M7 8L12 3L17 8M5 13V21H19V13";

    public const string Tools =
        "M4 7H11M17 7H20M4 17H7M13 17H20M17 7A3 3 0 1 1 11 7A3 3 0 1 1 17 7M13 17A3 3 0 1 1 7 17A3 3 0 1 1 13 17";

    public const string Wheel = ActionIcons.Wheel;
    public const string Undo = ActionIcons.Undo;
    public const string Arrange = "M12 2V22M2 12H22M9 5L12 2L15 5M9 19L12 22L15 19M5 9L2 12L5 15M19 9L22 12L19 15";
    public const string Close = "M5 5L19 19M19 5L5 19";
    public const string Corner = "M21 8L8 21M21 16L16 21";
    /// <summary>Leads to more.</summary>
    public const string Onward = "M9 4L17 12L9 20";

    /// <summary>Goes on to the next of a few choices.</summary>
    public const string Turn = "M6 9.5L12 3.5L18 9.5M6 14.5L12 20.5L18 14.5";

    public const string Open = "M4 8.5L12 16.5L20 8.5";
    public const string Light = "M18 12A6 6 0 1 1 6 12A6 6 0 1 1 18 12";
}
