using System.Numerics;
using PadShift.Core.Input;
using PadShift.Core.Settings;
using PadShift.Core.Tests.Fixtures;

namespace PadShift.Core.Tests.Motion;

public class MotionTests
{
    // Strong enough to move the pointer, and too gentle to be a deliberate move.
    private static readonly PadState NudgedPull = new() { RightTrigger = 1, LeftStick = new Vector2(0.35f, 0) };

    [Fact]
    public void StabilizationIgnoresANudgeWhilePulling()
    {
        var lab = new SessionHarness();
        var start = lab.Desktop.PointerPosition;
        lab.Hold(NudgedPull, 0.08);
        Assert.Equal(start, lab.Desktop.PointerPosition);
        lab.Hold(NudgedPull, 0.3);
        Assert.NotEqual(start, lab.Desktop.PointerPosition);
    }

    [Fact]
    public void StabilizationCanBeTurnedOff()
    {
        var lab = new SessionHarness();
        lab.Lab.Settings = LabSettings.Default with { ClickHoldMs = 0 };
        var start = lab.Desktop.PointerPosition;
        lab.Hold(NudgedPull, 0.08);
        Assert.NotEqual(start, lab.Desktop.PointerPosition);
    }

    [Fact]
    public void ClearMovementOverridesStabilization()
    {
        var lab = new SessionHarness();
        var start = lab.Desktop.PointerPosition;
        lab.Hold(new PadState { RightTrigger = 1, LeftStick = Vector2.UnitX }, 0.05);
        Assert.NotEqual(start, lab.Desktop.PointerPosition);
    }

    [Fact]
    public void RestingTriggerNeverFreezesThePointerForLong()
    {
        var lab = new SessionHarness();
        var start = lab.Desktop.PointerPosition;
        lab.Hold(NudgedPull with { RightTrigger = 0.1f }, 0.5);
        Assert.NotEqual(start, lab.Desktop.PointerPosition);
    }

    [Fact]
    public void MagnetSettlesOnANearbyTargetAfterRelease()
    {
        var lab = new SessionHarness(Abilities.Magnet | Abilities.Slowdown | Abilities.Jumps);
        lab.Lab.Settings = LabSettings.Default with { MagnetPull = 0.6 };
        var target = SessionHarness.MakeTarget("a", 530, 485);
        lab.Discovery.Current = SessionHarness.MakeScene(target);
        lab.Hold(new PadState { LeftStick = new Vector2(0.5f, 0) }, 0.04);
        lab.Idle(0.3);
        Assert.True(target.Bounds.Contains(lab.Desktop.PointerPosition), lab.Desktop.PointerPosition.ToString());
    }
}
