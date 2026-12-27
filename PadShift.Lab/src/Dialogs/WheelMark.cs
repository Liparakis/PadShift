using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using PadShift.Core.Settings;
using PadShift.Lab.Overlay;

namespace PadShift.Lab.Dialogs;

/// <summary>A small quick menu with one slice filled, to show which one is meant.</summary>
internal sealed class WheelMark : Control {
    private const double Side = 52;

    private readonly Geometry[] _slices = [
        .. Enumerable.Range(0, QuickMenuLayout.Places).Select(p => QuickMenuLayer.Slice(
                p, Side / (2 * QuickMenuLayer.Radius), new Point(Side / 2, Side / 2)
            )
        )
    ];

    private readonly int _place;

    public WheelMark(int place) {
        _place = place;
        (Width, Height) = (Side, Side);
    }

    public override void Render(DrawingContext context) {
        var ink = TextElement.GetForeground(this);
        for (var i = 0; i < _slices.Length; i++) {
            using var _ = context.PushOpacity(i == _place ? 1 : 0.22);
            context.DrawGeometry(ink, null, _slices[i]);
        }
    }
}
