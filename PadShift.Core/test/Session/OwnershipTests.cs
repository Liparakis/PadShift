using System.Numerics;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Core.Tests.Fixtures;

namespace PadShift.Core.Tests.Session;

/// <summary>Remapped controls, and handing the controller to PadShift's own window and back.</summary>
public class OwnershipTests {
    private static readonly ControlMap SwappedFace = ControlMap.Default.Assign(PadControl.A, PadControl.B);

    private static SessionHarness InApp(List<AppCommand> commands, Abilities abilities = Abilities.Jumps) {
        var harness = new SessionHarness(abilities);
        harness.Lab.AppCommandRequested += commands.Add;
        harness.Lab.IsAppInFront = true;
        harness.Idle();
        return harness;
    }

    private static void Remap(SessionHarness harness, ControlMap map) {
        harness.Lab.Settings = harness.Lab.Settings with { Controls = map };
    }

    [Fact]
    public void RemappedButtonsSwapWhatTheyDo() {
        var harness = new SessionHarness();
        Remap(harness, SwappedFace);
        harness.Idle();
        harness.Tap(PadButtons.B);
        Assert.Equal(["Primary down", "Primary up"], harness.Log);
        harness.Log.Clear();
        harness.Tap(PadButtons.A);
        Assert.Equal(["Back down", "Back up"], harness.Log);
    }

    [Fact]
    public void StopGestureUsesTheRealButtonsUnderAnyMap() {
        var harness = new SessionHarness();
        Remap(harness, ControlMap.Default.Assign(PadControl.View, PadControl.Menu));
        harness.Hold(new PadState { Buttons = PadButtons.View | PadButtons.Menu }, 1.2);
        Assert.Equal(SessionState.Stopped, harness.Lab.View.State);
    }

    [Theory]
    [InlineData(PadButtons.A, 0)]
    [InlineData(PadButtons.B, 0)]
    [InlineData(PadButtons.None, 1)]
    public void RemappingWhileSomethingIsHeldWaitsForItAndPressesNothingNew(PadButtons held, float trigger) {
        var harness = new SessionHarness();
        var pad = new PadState { Buttons = held, RightTrigger = trigger, LeftTrigger = trigger };
        harness.Hold(pad, 0.1);
        Remap(harness, SwappedFace.Assign(PadControl.LeftTrigger, PadControl.RightTrigger));
        var before = harness.Log.Count(l => l.EndsWith("down"));
        harness.Hold(pad, 0.1);
        harness.Idle(0.1);
        Assert.Equal(before, harness.Log.Count(l => l.EndsWith("down")));
        Assert.Equal(harness.Log.Count(l => l == "Primary down"), harness.Log.Count(l => l == "Primary up"));
        Assert.DoesNotContain("Secondary down", harness.Log);
    }

    [Fact]
    public void AStickCanPlayTheDPadWithoutRepeatingNearItsLimit() {
        var remapper = new ControlRemapper();
        var map = ControlMap.Default.Assign(PadControl.LeftStick, PadControl.DPad);

        PadState Tilt(float x) {
            return remapper.Apply(new PadState { LeftStick = new Vector2(x, 0) }, map);
        }

        Assert.Equal(PadButtons.None, Tilt(0.5f).Buttons);
        Assert.Equal(PadButtons.Right, Tilt(0.6f).Buttons);
        Assert.Equal(PadButtons.Right, Tilt(0.5f).Buttons);
        Assert.Equal(PadButtons.None, Tilt(0.3f).Buttons);
        Assert.Equal(Vector2.Zero, Tilt(1).LeftStick);
        Assert.Equal(new Vector2(0, -1), remapper.Apply(new PadState { Buttons = PadButtons.Up }, map).LeftStick);
    }

    [Fact]
    public void ButtonsBecomeCommandsInTheOwnWindowAndNeverReachTheDesktop() {
        var commands = new List<AppCommand>();
        var harness = InApp(commands);
        foreach (var button in (PadButtons[]) [
                     PadButtons.A, PadButtons.B, PadButtons.X, PadButtons.Y, PadButtons.Down,
                     PadButtons.LeftBumper, PadButtons.RightBumper, PadButtons.Menu, PadButtons.LeftStick,
                     PadButtons.RightStick
                 ]) harness.Tap(button);
        Assert.Equal(
            [
                AppCommand.Accept, AppCommand.Back, AppCommand.Reset, AppCommand.New, AppCommand.Down,
                AppCommand.PreviousWidget, AppCommand.NextWidget, AppCommand.Controllers, AppCommand.Undo
            ], commands
        );
        Assert.Empty(harness.Log);
    }

    [Theory]
    [InlineData(Abilities.Magnet)]
    [InlineData(Abilities.Magnet | Abilities.Slowdown | Abilities.Jumps)]
    public void ThePointerAndTriggerStillWorkInTheOwnWindow(Abilities abilities) {
        var harness = InApp([], abilities);
        var start = harness.Desktop.PointerPosition;
        harness.Hold(new PadState { LeftStick = new Vector2(1, 0), LeftTrigger = 1 }, 0.3);
        Assert.True(harness.Desktop.PointerPosition.X > start.X);
        Assert.False(harness.Discovery.Demand.Wanted);
        harness.Hold(new PadState { RightTrigger = 1, Buttons = PadButtons.A }, 0.1);
        harness.Hold(new PadState { Buttons = PadButtons.A }, 0.1);
        Assert.Equal(["Primary down", "Primary up"], harness.Log);
    }

    [Fact]
    public void AClickHeldWithAEndsWhenTheOwnWindowComesToTheFront() {
        var commands = new List<AppCommand>();
        var harness = new SessionHarness();
        harness.Lab.AppCommandRequested += commands.Add;
        var held = new PadState { Buttons = PadButtons.A };
        harness.Hold(held, 0.1);
        harness.Lab.IsAppInFront = true;
        harness.Hold(held, 0.1);
        Assert.Equal(["Primary down", "Primary up"], harness.Log);
        harness.Idle(0.1);
        Assert.Empty(commands);
    }

    [Fact]
    public void ADragWithTheTriggerSurvivesTheWindowItBringsToTheFront() {
        var harness = new SessionHarness();
        var pull = new PadState { RightTrigger = 1 };
        harness.Hold(pull, 0.1);
        harness.Lab.IsAppInFront = true;
        harness.Hold(pull, 0.1);
        Assert.Equal(["Primary down"], harness.Log);
        harness.Idle(0.1);
        Assert.Equal(["Primary down", "Primary up"], harness.Log);
    }

    [Fact]
    public void MovingThePointerOffTheOwnWindowHandsOverTheControllerAndBack() {
        var commands = new List<AppCommand>();
        var harness = InApp(commands);
        harness.Discovery.Current = SessionHarness.MakeScene(
            SessionHarness.MakeTarget("icon", 1000, 490), SessionHarness.MakeTarget("next", 1200, 490)
        );

        // The harness window ends at 900. The stick stays pushed across its edge.
        while (harness.Desktop.PointerPosition.X < 950)
            harness.Hold(new PadState { LeftStick = new Vector2(1, 0) }, 0.02);
        harness.Tap(PadButtons.Right);
        Assert.Equal("icon", harness.Lab.View.Highlight?.Id);
        harness.Tap(PadButtons.A);
        Assert.Equal(["Primary down", "Primary up"], harness.Log);
        Assert.Empty(commands);

        harness.Desktop.PointerPosition = new Vector2(500, 500);
        harness.Idle();
        harness.Tap(PadButtons.Down);
        Assert.Equal([AppCommand.Down], commands);
    }

    [Fact]
    public void TheOwnWindowKeepsTheControllerWhenItOpensAwayFromThePointer() {
        var commands = new List<AppCommand>();
        var harness = new SessionHarness();
        harness.Lab.AppCommandRequested += commands.Add;
        harness.Desktop.PointerPosition = new Vector2(1500, 500);
        harness.Lab.IsAppInFront = true;
        harness.Idle();
        harness.Desktop.PointerPosition += new Vector2(3, 0);
        harness.Tap(PadButtons.Down);
        Assert.Equal([AppCommand.Down], commands);
    }

    [Theory]
    [InlineData(PadButtons.None, 1)]
    [InlineData(PadButtons.LeftBumper, 0)]
    public void TheOwnerNeverChangesDuringADragOrUnderAModifier(PadButtons held, float trigger) {
        var commands = new List<AppCommand>();
        var harness = InApp(commands);
        var pad = new PadState { Buttons = held, RightTrigger = trigger };
        harness.Hold(pad, 0.05);
        harness.Desktop.PointerPosition = new Vector2(1500, 500);
        harness.Hold(pad, 0.05);
        harness.Hold(pad with { Buttons = held | PadButtons.B }, 0.05);
        harness.Hold(pad, 0.05);
        Assert.DoesNotContain("Back down", harness.Log);
        harness.Idle(0.1);
        harness.Tap(PadButtons.B);
        Assert.Contains("Back down", harness.Log);
    }

    [Fact]
    public void AButtonHeldWhileLeavingTheOwnWindowDoesNothingElsewhere() {
        var harness = InApp([]);
        var held = new PadState { Buttons = PadButtons.B | PadButtons.Down };
        harness.Hold(held, 0.1);
        harness.Lab.IsAppInFront = false;
        harness.Hold(held, 1);
        harness.Idle(0.1);
        Assert.Empty(harness.Log);
    }
}
