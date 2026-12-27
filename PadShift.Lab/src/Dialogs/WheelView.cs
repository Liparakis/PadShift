using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>The quick menu drawn by the same code as while it is open, with a button on each slice.</summary>
internal sealed class WheelView : Canvas {
    private const double Side = 344;
    private const double Scale = Side / (2 * QuickMenuLayer.Radius);
    private static readonly Point Middle = new(Side / 2, Side / 2);
    private readonly Face _face;

    /// <param name="open">The place the rest of the screen is about.</param>
    /// <param name="build">Makes the button of a place, given the outline of its slice.</param>
    public WheelView(
        QuickMenuLayout layout,
        Func<string, string> nameOf,
        ButtonSymbols symbols,
        ControlMap map,
        int open,
        Func<int, ButtonOutline, ActionButton> build
    ) {
        (Width, Height) = (Side, Side);
        _face = new Face(layout, nameOf, symbols, map) { Width = Side, Height = Side, IsHitTestVisible = false };
        _face.Choose(open);
        Children.Add(_face);
        for (var i = 0; i < QuickMenuLayout.Places; i++) {
            var place = i;
            var shape = QuickMenuLayer.Slice(place, Scale, Middle);
            var button = build(place, new ButtonOutline(shape.Bounds, () => shape));
            (button.Width, button.Height) = (shape.Bounds.Width, shape.Bounds.Height);
            SetLeft(button, shape.Bounds.X);
            SetTop(button, shape.Bounds.Y);
            button.GotFocus += (_, _) => _face.Choose(place);
            button.LostFocus += (_, _) => _face.Choose(open);
            Children.Add(button);
        }
    }

    private sealed class Face(
        QuickMenuLayout layout,
        Func<string, string> nameOf,
        ButtonSymbols symbols,
        ControlMap map
    ) : Control {
        private int? _chosen;

        public void Choose(int? place) {
            _chosen = place;
            InvalidateVisual();
        }

        public override void Render(DrawingContext context) {
            using var _ = context.PushTransform(
                Matrix.CreateScale(Scale, Scale) * Matrix.CreateTranslation(Middle.X, Middle.Y)
            );
            QuickMenuLayer.DrawWheel(
                context, new QuickMenuView(layout, _chosen, true), nameOf, symbols, map, Abilities.None, isEditing: true
            );
        }
    }
}
