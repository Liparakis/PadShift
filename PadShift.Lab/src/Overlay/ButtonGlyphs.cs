using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using PadShift.Core.Input;

namespace PadShift.Lab.Overlay;

/// <summary>Line drawings of controller buttons, with the symbols printed on the user's controller.</summary>
internal static class ButtonGlyphs {
    private const double DrawnHeight = 28;
    private static readonly Geometry Cross = Geometry.Parse("M9 9L19 19M19 9L9 19");
    private static readonly Geometry Ring = Geometry.Parse("M19.5 14A5.5 5.5 0 1 1 8.5 14A5.5 5.5 0 1 1 19.5 14Z");
    private static readonly Geometry Square = Geometry.Parse("M9 9H19V19H9Z");
    private static readonly Geometry Triangle = Geometry.Parse("M14 7.5L20.5 18.5H7.5Z");
    private static readonly Geometry DPad = Geometry.Parse("M10 2H18V10H26V18H18V26H10V18H2V10H10Z");

    private static readonly Geometry Create = Geometry.Parse(
        "M12 9H19Q21 9 21 12V21Q21 23 19 23H12Q10 23 10 21V12Q10 9 12 9ZM15 5V2M9 6L6 3M5 10H2"
    );

    private static readonly Geometry XboxView = Geometry.Parse("M12 12H25V22H12ZM9 17H5V6H18V9");
    private static readonly Geometry Plus = Geometry.Parse("M14 6V22M6 14H22");
    private static readonly Geometry Minus = Geometry.Parse("M6 14H22");
    private static readonly Geometry Lines = Geometry.Parse("M6 8H24M6 14H24M6 20H24");

    public static double Width(PadControl control, double height) {
        return height / DrawnHeight * DrawnWidth(control);
    }

    public static void Draw(
        DrawingContext context,
        PadControl control,
        Point corner,
        double height,
        ButtonSymbols symbols,
        Color? color = null
    ) {
        var scale = height / DrawnHeight;
        using var _ = context.PushTransform(
            Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(corner.X, corner.Y)
        );
        var ink = color ?? OverlayPalette.Light;
        var pen = OverlayPalette.Line(ink, 1.8);
        var symbol = Symbol(control, symbols);
        if (control is PadControl.A or PadControl.B or PadControl.X or PadControl.Y) {
            context.DrawEllipse(null, pen, new Point(14, 14), 12, 12);
            if (symbols == ButtonSymbols.PlayStation && control == PadControl.B)
                context.DrawEllipse(null, pen, new Point(14, 14), 5.5, 5.5);
        } else if (symbol is null)
            context.DrawRectangle(null, pen, new Rect(1.5, 4, DrawnWidth(control) - 3, 20), 6, 6);

        if (symbol is not null) context.DrawGeometry(null, pen, symbol);
        if (ArmOf(control) is { } arm) context.DrawRectangle(new ImmutableSolidColorBrush(ink), null, arm);
        if (Text(control, symbols) is not { } text) return;
        var label = OverlayPalette.Strong(text, 14, new ImmutableSolidColorBrush(ink));
        context.DrawText(label, new Point((DrawnWidth(control) - label.Width) / 2, 14 - label.Height / 2));
    }

    /// <summary>The symbol printed on a face button, or null when it shows a letter. Drawn around (14, 14).</summary>
    public static Geometry? Shape(PadControl control, ButtonSymbols symbols) {
        return symbols == ButtonSymbols.PlayStation && control == PadControl.B ? Ring : Symbol(control, symbols);
    }

    private static double DrawnWidth(PadControl control) {
        return control switch {
            PadControl.A or PadControl.B or PadControl.X or PadControl.Y or PadControl.DPad
                or (>= PadControl.DPadUp and <= PadControl.DPadRight) => 28,
            PadControl.View or PadControl.Menu => 30,
            _ => 38
        };
    }

    // The part of the D-pad or the touchpad that is pressed.
    private static Rect? ArmOf(PadControl control) {
        return control switch {
            PadControl.DPadUp => new Rect(10, 2, 8, 8),
            PadControl.DPadDown => new Rect(10, 18, 8, 8),
            PadControl.DPadLeft => new Rect(2, 10, 8, 8),
            PadControl.DPadRight => new Rect(18, 10, 8, 8),
            _ when control == PadControls.TouchpadLeft => new Rect(5, 7.5, 12, 13),
            _ when control == PadControls.TouchpadRight => new Rect(21, 7.5, 12, 13),
            _ => null
        };
    }

    private static Geometry? Symbol(PadControl control, ButtonSymbols symbols) {
        return (control, symbols) switch {
            (PadControl.DPad or (>= PadControl.DPadUp and <= PadControl.DPadRight), _) => DPad,
            (PadControl.Menu, ButtonSymbols.Nintendo) => Plus,
            (PadControl.Menu, _) => Lines,
            (PadControl.View, ButtonSymbols.Nintendo) => Minus,
            (PadControl.View, ButtonSymbols.PlayStation) => Create,
            (PadControl.View, _) => XboxView,
            (PadControl.A, ButtonSymbols.PlayStation) => Cross,
            (PadControl.X, ButtonSymbols.PlayStation) => Square,
            (PadControl.Y, ButtonSymbols.PlayStation) => Triangle,
            _ => null
        };
    }

    // Controls are named by position. Nintendo prints A and B, and X and Y, the other way around.
    public static string? Text(PadControl control, ButtonSymbols symbols) {
        return (control, symbols) switch {
            (PadControl.LeftStick, _) => "LS",
            (PadControl.RightStick, _) => "RS",
            (PadControl.LeftStickClick, _) => "L3",
            (PadControl.RightStickClick, _) => "R3",
            (PadControl.LeftPaddle1, _) => "PL1",
            (PadControl.RightPaddle1, _) => "PR1",
            (PadControl.LeftPaddle2, _) => "PL2",
            (PadControl.RightPaddle2, _) => "PR2",
            _ when PadControls.IsTouchpadHalf(control) => null,
            _ when control == PadControls.Touchpad => "TP",
            (>= PadControl.Extra1, _) => $"E{control - PadControl.Extra1 + 1}",
            (PadControl.LeftBumper, ButtonSymbols.PlayStation) => "L1",
            (PadControl.RightBumper, ButtonSymbols.PlayStation) => "R1",
            (PadControl.LeftTrigger, ButtonSymbols.PlayStation) => "L2",
            (PadControl.RightTrigger, ButtonSymbols.PlayStation) => "R2",
            (PadControl.LeftBumper, ButtonSymbols.Nintendo) => "L",
            (PadControl.RightBumper, ButtonSymbols.Nintendo) => "R",
            (PadControl.LeftTrigger, ButtonSymbols.Nintendo) => "ZL",
            (PadControl.RightTrigger, ButtonSymbols.Nintendo) => "ZR",
            (PadControl.LeftBumper, _) => "LB",
            (PadControl.RightBumper, _) => "RB",
            (PadControl.LeftTrigger, _) => "LT",
            (PadControl.RightTrigger, _) => "RT",
            (PadControl.A, ButtonSymbols.Nintendo) => "B",
            (PadControl.B, ButtonSymbols.Nintendo) => "A",
            (PadControl.X, ButtonSymbols.Nintendo) => "Y",
            (PadControl.Y, ButtonSymbols.Nintendo) => "X",
            (PadControl.A or PadControl.B or PadControl.X or PadControl.Y, ButtonSymbols.Xbox) => control.ToString(),
            _ => null
        };
    }
}
