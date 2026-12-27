using System.Numerics;
using PadShift.Core.Input;
using PadShift.Core.Motion;
using PadShift.Core.Settings;
using PadShift.Core.Tests.Fixtures;

namespace PadShift.Core.Tests.Motion;

public class HandMotionTests {
    private static readonly LabSettings On = LabSettings.Default with { TouchpadSpeed = 1, GyroSpeed = 1 };

    [Fact]
    public void BothAreOffUntilChosen() =>
        Assert.Equal(
            Vector2.Zero,
            HandMotion.Step(new PadState { Touch = Vector2.One, Turn = Vector2.One }, 1, 0.01, LabSettings.Default)
        );

    [Fact]
    public void TurningOnlyAimsWhileTheTriggerIsHeldAndDriftDoesNothing() {
        var turning = new PadState { Turn = new Vector2(1, 0) };
        Assert.Equal(Vector2.Zero, HandMotion.Step(turning, 0, 0.01, On));
        Assert.True(HandMotion.Step(turning, 1, 0.01, On).X > 5);
        Assert.Equal(Vector2.Zero, HandMotion.Step(new PadState { Turn = new Vector2(0.02f, 0) }, 1, 0.01, On));
    }

    [Fact]
    public void AFingerMovesThePointerButNotWhileTyping() {
        var lab = new SessionHarness(Abilities.None);
        lab.Lab.Settings = On;
        lab.Idle(0.05);
        var before = lab.Desktop.PointerPosition;
        lab.Hold(new PadState { Touch = new Vector2(0.01f, 0) }, 0.05);
        Assert.True(lab.Desktop.PointerPosition.X > before.X + 10);
        lab.Tap(PadButtons.Y);
        before = lab.Desktop.PointerPosition;
        lab.Hold(new PadState { Touch = new Vector2(0.01f, 0) }, 0.05);
        Assert.Equal(before, lab.Desktop.PointerPosition);
    }
}
