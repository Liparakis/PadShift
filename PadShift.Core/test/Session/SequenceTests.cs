using System.Numerics;
using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Core.Tests.Fixtures;

namespace PadShift.Core.Tests.Session;

public class SequenceTests {
    private const string Mine = "user:action/01";
    private readonly List<bool> _accepted = [];
    private readonly SessionHarness _lab = new();

    private void Use(string steps) {
        var sequence = ActionSequence.Parse(steps)!;
        _lab.Lab.ActionRequested += id => {
            if (id == Mine) _accepted.Add(_lab.Lab.Play(id, sequence));
            else _lab.Log.Add(id);
        };
        _lab.Lab.Settings = LabSettings.Default with {
            Controls = ControlMap.Default.WithAction(PadControl.RightBumper, Mine)
        };
        _lab.Idle(0.05);
    }

    [Fact]
    public void StepsRunInOrderWithTheirWaits() {
        Use("padshift:copy padshift:last_window user:action/02@500 padshift:paste");
        _lab.Tap(PadButtons.RightBumper);
        _lab.Idle(0.1);
        Assert.Equal(["Copy", "LastWindow"], _lab.Log);
        _lab.Idle(0.3);
        Assert.Equal(2, _lab.Log.Count);
        _lab.Idle(1);
        Assert.Equal(["Copy", "LastWindow", "user:action/02", "Paste"], _lab.Log);
    }

    [Fact]
    public void ItGoesOnWhenTheProfileChangesAndStopsWithPadShift() {
        Use("padshift:copy padshift:paste@300 padshift:undo@300");
        _lab.Tap(PadButtons.RightBumper);
        _lab.Lab.Settings = _lab.Lab.Settings with { Controls = ControlMap.Default };
        _lab.Idle(0.45);
        Assert.Equal(["Copy", "Paste"], _lab.Log);
        _lab.Lab.ToggleStopped();
        _lab.Idle(0.1);
        _lab.Lab.ToggleStopped();
        _lab.Idle(1);
        Assert.Equal(["Copy", "Paste"], _lab.Log);
    }

    [Fact]
    public void ItsButtonStopsItAndItCannotRunItself() {
        Use($"padshift:copy {Mine}@200 padshift:paste@200");
        _lab.Tap(PadButtons.RightBumper);
        _lab.Idle(1);
        Assert.Equal(["Copy", "Paste"], _lab.Log);
        Assert.Equal([true, false], _accepted);
        _lab.Tap(PadButtons.RightBumper);
        _lab.Tap(PadButtons.RightBumper);
        _lab.Idle(1);
        Assert.Equal(["Copy", "Paste", "Copy"], _lab.Log);
    }

    [Theory]
    [InlineData("")]
    [InlineData("calc")]
    [InlineData("padshift:copy  padshift:paste")]
    [InlineData("padshift:copy@")]
    [InlineData("padshift:copy@-5")]
    [InlineData("padshift:copy@10001")]
    public void UnusualStepsAreRefused(string steps) {
        Assert.Null(ActionSequence.Parse(steps));
    }

    [Fact]
    public void ItIsReadBackAsWrittenAndHasALimit() {
        const string steps = "padshift:copy user:action/02@500 padshift:paste";
        Assert.Equal(steps, ActionSequence.Parse(steps)!.ToString());
        Assert.Null(
            ActionSequence.Parse(string.Join(' ', Enumerable.Repeat("padshift:copy", ActionSequence.MostSteps + 1)))
        );
    }

    [Fact]
    public void AnotherProgramThatReadsTheControllerIsExplained() {
        var asked = new List<LabCommand>();
        _lab.Lab.CommandRequested += asked.Add;
        Scroll(1);
        Assert.Empty(asked);
        Scroll(-1);
        Assert.Equal([LabCommand.ExplainClash], asked);

        // As Steam's desktop layout does: the stick that scrolls here moves the pointer too.
        void Scroll(int way) {
            for (var i = 0; i < 50; i++) {
                _lab.Desktop.PointerPosition += new Vector2(0, way * 2);
                _lab.Hold(new PadState { RightStick = new Vector2(0, way) });
            }

            _lab.Idle();
        }
    }

    [Fact]
    public void ABlockedPointerIsNoticedButTheEdgeOfTheScreenIsNot() {
        _lab.Desktop.Limit = _ => new Vector2(1999, 500);
        _lab.Hold(new PadState { LeftStick = Vector2.UnitX }, 1);
        Assert.Null(_lab.Lab.View.Notice);
        _lab.Desktop.Limit = _ => new Vector2(900, 500);
        _lab.Hold(new PadState { LeftStick = Vector2.UnitX }, 1);
        Assert.Contains("blocking", _lab.Lab.View.Notice?.Text);
    }
}
