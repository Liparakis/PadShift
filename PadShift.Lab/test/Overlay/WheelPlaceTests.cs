using Avalonia;
using PadShift.Core.Settings;
using PadShift.Lab.Overlay;

namespace PadShift.Lab.Tests.Overlay;

public class WheelPlaceTests {
    [Fact]
    public void AWheelIsAlwaysCompletelyOnTheDisplay() {
        // A usual display, one to the left of it, one standing upright, and a small one.
        foreach (var display in new[] {
                     new Rect(0, 0, 1920, 1080), new Rect(-2560, -200, 2560, 1440), new Rect(0, 0, 1080, 1920),
                     new Rect(0, 0, 1280, 720)
                 })
        foreach (var place in Enum.GetValues<WheelPlace>())
        foreach (var size in new[] { 0.6, 1 })
        foreach (var wish in new[] { 0.6, 1, 2.5, 5 })
        foreach (var pointer in new[] { display.TopLeft, display.BottomRight, display.Center }) {
            var (middle, scale) = QuickMenuLayer.PlaceOn(
                display, Math.Max(0.8, Math.Min(display.Width, display.Height) / 1080) * wish,
                LabSettings.Default with { WheelPlace = (double) place, WheelSize = size }, pointer
            );
            var radius = QuickMenuLayer.Radius * scale;
            Assert.True(
                display.Contains(new Rect(middle.X - radius, middle.Y - radius, 2 * radius, 2 * radius)),
                $"{display} {place} {size} {wish} {pointer}"
            );
            // The overlay window is only this large, so a part outside it would be cut off.
            Assert.True(
                QuickMenuLayer.AreaOf(middle, scale)
                              .Contains(new Rect(middle.X - radius, middle.Y - radius, 2 * radius, 2 * radius))
            );
        }
    }

    [Fact]
    public void AtThePointerMeansRightThereWhenThereIsRoom() {
        var (middle, _) = QuickMenuLayer.PlaceOn(
            new Rect(0, 0, 1920, 1080), 1, LabSettings.Default with { WheelPlace = (double) WheelPlace.Pointer },
            new Point(700, 520)
        );
        Assert.Equal(new Point(700, 520), middle);
    }
}
