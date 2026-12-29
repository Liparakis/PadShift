namespace PadShift.Lab.Studio;

/// <summary>How a new piece looks until the user changes it.</summary>
internal static class NewElements {
    private const double Beside = 24;

    /// <summary>Near the middle of the design, and never larger than it.</summary>
    public static Element Of(ElementKind kind, Design design) {
        var (width, height) = kind switch {
            ElementKind.Text => (260.0, 60.0), ElementKind.Picture => (300, 200), ElementKind.Box => (200, 120),
            ElementKind.Slider =>
                (264, 30), ElementKind.Curve =>
                    (160, 160), ElementKind.Circle =>
                        (120, 120), ElementKind.Icon => (64, 64), ElementKind.Bar => (260, 14),
            ElementKind.Ways => (800, 26), ElementKind.Hints => (400, 34),
            // As its drawing is, see PadView.
            _ => (
                480, 480 * (Shell.ControllerArt.SheetHeight + Shell.PadView.Headroom) / Shell.ControllerArt.SheetWidth
            )
        };
        var fit = Math.Min(1, Math.Min(design.Width * 0.9 / width, design.Height * 0.9 / height));
        (width, height) = (Math.Round(width * fit), Math.Max(1, Math.Round(height * fit)));
        var (x, y) = (Math.Round((design.Width - width) / 2), Math.Round((design.Height - height) / 2));
        // Beside one that is there already, or nobody would see that something was added.
        for (var i = 0; i < 10 && design.Elements.Any(IsThere); i++) (x, y) = (x + Beside, y + Beside);
        var element = new Element(design.FreeId(kind), kind, x, y, width, height);
        return kind switch {
            ElementKind.Text => element with { Text = Texts.Of("design.text"), Size = 32, Align = Side.Middle },
            ElementKind.Box => element with { Color = "raised", Round = 16 },
            ElementKind.Circle => element with { Color = Paint.Accent },
            ElementKind.Icon => element with { Icon = Core.Actions.BuiltInActions.Click },
            ElementKind.Bar =>
                element with { Color = Paint.Accent, LineColor = "raised", Round = 7, Value = "Battery" },
            ElementKind.Slider => element with { Setting = "pointer.speed", Round = 10 },
            ElementKind.Controller => element with { IsUsed = design.IsPage && design.UsedPad is null },
            ElementKind.Ways => element with { Button = LiveValue.Chosen },
            _ => element
        };

        bool IsThere(Element other) {
            return Math.Abs(other.X + other.Width / 2 - x - width / 2) < Beside &&
                   Math.Abs(other.Y + other.Height / 2 - y - height / 2) < Beside;
        }
    }
}
