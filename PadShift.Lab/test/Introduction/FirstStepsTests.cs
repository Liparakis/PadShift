using System.Numerics;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Lab.Introduction;

namespace PadShift.Lab.Tests.Introduction;

public sealed class FirstStepsTests {
    private static readonly LabView Running = LabView.Initial with { State = SessionState.Running };
    private readonly FirstSteps _steps = new();
    private double _now;

    [Fact]
    public void ItGoesOnWhenTheUserDoesIt() {
        Pass(new PadState(), 0.2);
        Assert.Equal("steps.move", _steps.Now?.Text);
        Pass(new PadState { LeftStick = Vector2.UnitX }, 2);
        Assert.Equal("steps.click", _steps.Now?.Text);
        // The stick that was meant before does nothing for this one.
        Pass(new PadState { LeftStick = Vector2.UnitX }, 2);
        Assert.Equal("steps.click", _steps.Now?.Text);
        Pass(new PadState { RightTrigger = 1 }, 2);
        Assert.Equal("steps.scroll", _steps.Now?.Text);
    }

    [Fact]
    public void WhoIgnoresItIsLeftAlone() {
        Pass(new PadState(), 31);
        Assert.True(_steps.IsOver);
        Assert.Null(_steps.Now);
    }

    [Fact]
    public void ItWaitsForAController() {
        for (var i = 0; i < 600; i++) _steps.Update(default, LabView.Initial, _now += 0.1);
        Assert.False(_steps.IsOver);
        Assert.Null(_steps.Now);
    }

    private void Pass(PadState reading, double seconds) {
        for (var end = _now + seconds; _now < end;) _steps.Update(reading, Running, _now += 0.1);
    }
}
