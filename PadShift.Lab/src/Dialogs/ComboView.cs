using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using PadShift.Core.Input;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>The buttons of a combo in the order they are pressed, in as many rows as they need.</summary>
internal static class ComboView {
    public static WrapPanel Of(IReadOnlyList<PadControl> buttons, ControllerType type, double height) {
        var row = new WrapPanel();
        for (var i = 0; i < buttons.Count; i++) {
            var glyph = new GlyphView(buttons[i], type.Symbols, height);
            var part = new StackPanel {
                Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2), Children = { glyph }
            };
            if (i < buttons.Count - 1)
                part.Children.Add(new IconView("M9 6L15 12L9 18", height * 0.8) { Opacity = Theme.Quiet });
            row.Children.Add(part);
        }

        return row;
    }
}
