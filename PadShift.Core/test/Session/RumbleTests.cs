using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Core.Tests.Fixtures;

namespace PadShift.Core.Tests.Session;

public class RumbleTests
{
    [Fact]
    public void EachReasonCanBeTurnedOffButStoppingAlwaysVibrates()
    {
        var lab = new SessionHarness();
        var felt = new List<double>();
        lab.Lab.RumbleRequested += felt.Add;
        lab.Tap(PadButtons.A);
        Assert.Contains(felt, s => s > 0);

        felt.Clear();
        lab.Lab.Settings = LabSettings.Default with { RumbleOnClicks = 0 };
        lab.Idle();
        lab.Tap(PadButtons.A);
        Assert.All(felt, s => Assert.Equal(0, s));

        felt.Clear();
        lab.Hold(new PadState { Buttons = PadButtons.View | PadButtons.Menu }, 1.2);
        Assert.Equal(SessionState.Stopped, lab.Lab.View.State);
        Assert.Contains(1.0, felt);
    }
}
