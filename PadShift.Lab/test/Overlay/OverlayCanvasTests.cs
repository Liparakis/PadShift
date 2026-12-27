using System.Numerics;
using PadShift.Core.Diagnostics;
using PadShift.Core.Geometry;
using PadShift.Core.Input;
using PadShift.Core.Scene;
using PadShift.Core.Session;
using PadShift.Lab.Overlay;

namespace PadShift.Lab.Tests.Overlay;

public class OverlayCanvasTests {
    [Fact]
    public void AskedToRedrawItCountsAsMovingUntilItHasDrawn() {
        // The window asks before the first frame of a glide is drawn. A "no" here would leave the ring on the old
        // target.
        var state = new OverlayState(
            new LabSession(null!, null!, new LabTimings()), () => SceneSnapshot.Empty, () => Vector2.Zero,
            () => ControllerType.DualSense, id => id
        );
        var canvas = new OverlayCanvas(state, new PixelRect(0, 0, 100, 100));
        Assert.False(canvas.IsMoving);
        canvas.Redraw();
        Assert.True(canvas.IsMoving);
    }

    [Fact]
    public void TheMicrophoneSignStaysUntilItIsTakenAway() {
        var state = new OverlayState(
            new LabSession(null!, null!, new LabTimings()), () => SceneSnapshot.Empty, () => Vector2.Zero,
            () => ControllerType.DualSense, id => id
        );
        Assert.False(state.HasContent);
        state.Standing = "Listening";
        state.Refresh();
        Assert.True(state.HasContent);
        Assert.Equal("Listening", state.Message?.Text);
        Assert.True(double.IsPositiveInfinity(state.MessageRest));
        state.Standing = null;
        Assert.NotEqual("Listening", state.Message?.Text);
    }
}
