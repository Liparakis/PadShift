using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Core.Tests.Fixtures;

namespace PadShift.Core.Tests.Session;

public class TextSelectionTests
{
    private readonly SessionHarness _lab = new(Abilities.Jumps);

    public TextSelectionTests()
    {
        _lab.Lab.Settings = LabSettings.Default with { Controls = ControlMap.Default.WithAction(PadControl.Menu, BuiltInActions.SelectText) };
        _lab.Idle();
        Tap(PadButtons.Menu);
    }

    [Fact]
    public void TheDPadExtendsByWordsAndLines()
    {
        Tap(PadButtons.Right);
        Tap(PadButtons.Left);
        Tap(PadButtons.Up);
        Tap(PadButtons.Down);
        Assert.Equal(["SelectWordRight", "SelectWordLeft", "SelectUp", "SelectDown"], _lab.Log);
        Assert.Contains("Selecting", _lab.Lab.View.Notice?.Text);
    }

    [Fact]
    public void ThePrecisionTriggerSelectsLetters()
    {
        _lab.Hold(new PadState { LeftTrigger = 1 }, 0.05);
        _lab.Hold(new PadState { LeftTrigger = 1, Buttons = PadButtons.Right }, 0.05);
        Assert.Equal(["SelectRight"], _lab.Log);
    }

    [Fact]
    public void BackOnlyEndsIt()
    {
        Tap(PadButtons.B);
        Assert.Empty(_lab.Log);
        Tap(PadButtons.B);
        Assert.Equal(["Back down", "Back up"], _lab.Log);
        _lab.Log.Clear();
        Tap(PadButtons.Right);
        Assert.DoesNotContain(_lab.Log, l => l.StartsWith("Select", StringComparison.Ordinal));
    }

    [Fact]
    public void CopyingUsesItAndEndsIt()
    {
        _lab.Hold(new PadState { Buttons = PadButtons.X }, 0.6);
        _lab.Idle(0.3);
        Tap(PadButtons.B);
        Assert.Equal(["Copy", "Back down", "Back up"], _lab.Log);
    }

    [Fact]
    public void AskingAgainOrLosingTheControllerEndsIt()
    {
        Tap(PadButtons.Menu);
        Tap(PadButtons.B);
        Assert.Equal(["Back down", "Back up"], _lab.Log);
        Tap(PadButtons.Menu);
        _lab.Log.Clear();
        _lab.Lab.ToggleStopped();
        _lab.Idle();
        _lab.Lab.ToggleStopped();
        _lab.Idle();
        Tap(PadButtons.B);
        Assert.Equal(["Back down", "Back up"], _lab.Log);
    }

    private void Tap(PadButtons button)
    {
        _lab.Tap(button);
        _lab.Idle(0.6);
    }
}
