using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using PadShift.Core.Input;
using PadShift.Lab.Overlay;

namespace PadShift.Lab.Shell;

/// <summary>A line drawing in the color of the text around it.</summary>
internal sealed class IconView : Control
{
    private const double DrawnSize = 24;
    private readonly Geometry _shape;
    private readonly Geometry? _solid;
    private readonly double _weight;

    static IconView() => AffectsRender<IconView>(TextElement.ForegroundProperty);

    /// <param name="solid">The part that is filled, if any.</param>
    public IconView(string path, double size, double weight = 1.55, string? solid = null)
    {
        (_shape, _solid, _weight) = (Geometry.Parse(path), solid is null ? null : Geometry.Parse(solid), weight);
        Width = Height = size;
    }

    public override void Render(DrawingContext context)
    {
        var ink = TextElement.GetForeground(this);
        using var _ = context.PushTransform(Matrix.CreateScale(Width / DrawnSize, Height / DrawnSize));
        context.DrawGeometry(
            null, new Pen(ink, _weight, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), _shape);
        if (_solid is not null) context.DrawGeometry(ink, new Pen(ink, _weight, lineJoin: PenLineJoin.Round), _solid);
    }
}

/// <summary>A controller button in the color of the text around it.</summary>
internal sealed class GlyphView : Control
{
    private readonly PadControl _control;
    private readonly ButtonSymbols _symbols;

    static GlyphView() => AffectsRender<GlyphView>(TextElement.ForegroundProperty);

    public GlyphView(PadControl control, ButtonSymbols symbols, double height)
    {
        (_control, _symbols) = (control, symbols);
        Height = height;
        Width = ButtonGlyphs.Width(control, height);
    }

    public override void Render(DrawingContext context) => ButtonGlyphs.Draw(
        context, _control, default, Height, _symbols, (TextElement.GetForeground(this) as ISolidColorBrush)?.Color);
}

internal static class Icons
{
    public const string Minimize = "M5 12H19";
    public const string Maximize = "M5.5 5.5H18.5V18.5H5.5Z";
    public const string Window = "M4 6.5A2 2 0 0 1 6 4.5H18A2 2 0 0 1 20 6.5V17.5A2 2 0 0 1 18 19.5H6A2 2 0 0 1 4 17.5ZM4 9H20";
    public const string Power = "M12 3.5V11.5M7.2 6.6A7.5 7.5 0 1 0 16.8 6.6";
    public const string Restore = "M5 8.5H15.5V19H5ZM8.5 8.5V5H19V15.5H15.5";
    public const string CloseWindow = "M5.5 5.5L18.5 18.5M18.5 5.5L5.5 18.5";
    public const string Cursor = "M5 4L19.5 10.8L13.2 13L10.8 19.5Z";
    public const string Magnetic = "M4.5 4H9.5V12.5A2.5 2.5 0 0 0 14.5 12.5V4H19.5V12.5A7.5 7.5 0 0 1 4.5 12.5Z";
    public const string MagneticSolid = "M4.5 4H9.5V7.5H4.5ZM14.5 4H19.5V7.5H14.5Z";
    public const string Hybrid = "M9 16H6.5V11.5H2V6.5H6.5V2H11.5V6.5H16V9";
    public const string HybridSolid = "M12.5 12.5L21.5 16L17.6 17.6L16 21.5Z";
    public const string Apps = "M5 5H10V10H5ZM14 5H19V10H14ZM5 14H10V19H5ZM14 14H19V19H14Z";
    public const string Slowdown = "M3 12H7M9.5 12H12.5M14.5 12H16M17.5 12H18.3M21 5V19";
    public const string Tune = "M12 3L13.8 9.2L20 11L13.8 12.8L12 19L10.2 12.8L4 11L10.2 9.2ZM18.5 16V21M16 18.5H21";
    public const string Tick = "M4 12L10 18L20 6";
    public const string Add = "M12 4V20M4 12H20";
    public const string Rename = "M4 20L5 15L16 4L20 8L9 19ZM13 7L17 11";
    public const string Delete = "M4 7H20M9 7V4H15V7M6 7L7 21H17L18 7M10 11V17M14 11V17";
    public const string Share = "M12 15V3M7 8L12 3L17 8M5 13V21H19V13";
    public const string Tools = "M4 7H11M17 7H20M4 17H7M13 17H20M17 7A3 3 0 1 1 11 7A3 3 0 1 1 17 7M13 17A3 3 0 1 1 7 17A3 3 0 1 1 13 17";
    public const string Wheel = "M21 12A9 9 0 1 1 3 12A9 9 0 1 1 21 12M15.5 12A3.5 3.5 0 1 1 8.5 12A3.5 3.5 0 1 1 15.5 12M14.5 9.5L18.4 5.6M9.5 9.5L5.6 5.6M14.5 14.5L18.4 18.4M9.5 14.5L5.6 18.4";
    public const string Undo = "M9 5L4 10L9 15M4 10H14A5 5 0 0 1 14 20H9";
    public const string Arrange = "M12 2V22M2 12H22M9 5L12 2L15 5M9 19L12 22L15 19M5 9L2 12L5 15M19 9L22 12L19 15";
    public const string Close = "M5 5L19 19M19 5L5 19";
    public const string Corner = "M21 8L8 21M21 16L16 21";
    public const string Open = "M4 8.5L12 16.5L20 8.5";
    public const string Light = "M18 12A6 6 0 1 1 6 12A6 6 0 1 1 18 12";
}
