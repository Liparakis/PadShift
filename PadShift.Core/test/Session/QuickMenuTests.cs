using System.Numerics;
using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Core.Tests.Fixtures;

namespace PadShift.Core.Tests.Session;

public class QuickMenuTests {
    private readonly SessionHarness _lab = new();

    private static PadState Menu(float x = 0, float y = 0, PadButtons more = PadButtons.None) {
        return new PadState { Buttons = PadButtons.Menu | more, LeftStick = new Vector2(x, y) };
    }

    private static PadState Stick(float x, float y) {
        return new PadState { LeftStick = new Vector2(x, y) };
    }

    [Fact]
    public void ATapStillOpensStartAndAnEmptyHoldLeavesItOpen() {
        _lab.Tap(PadButtons.Menu);
        Assert.Equal(["StartMenu"], _lab.Log);
        _lab.Hold(Menu(), 0.5);
        Assert.NotNull(_lab.Lab.View.Menu);
        _lab.Idle(1);
        Assert.True(_lab.Lab.View.Menu is { StaysOpen: true, Chosen: null });
        Assert.Equal(["StartMenu"], _lab.Log);

        // Any way out works, and a click with nothing chosen is one.
        _lab.Tap(PadButtons.A);
        Assert.Null(_lab.Lab.View.Menu);
        Assert.Equal(["StartMenu"], _lab.Log);
    }

    [Fact]
    public void OneThumbCanUseTheMovementMenuSinceNothingHasToBeHeld() {
        _lab.Lab.Abilities = Abilities.Jumps;
        _lab.Hold(new PadState { Buttons = PadButtons.View }, 0.6);
        _lab.Idle(0.3);
        Assert.True(_lab.Lab.View.Menu is { IsMovement: true, StaysOpen: true });

        // Turning something on or off leaves it open for the next one.
        foreach (var (way, after) in new[] {
                     (PadButtons.Up, Abilities.Jumps | Abilities.Magnet),
                     (PadButtons.Right, Abilities.Jumps | Abilities.Magnet | Abilities.Slowdown),
                     (PadButtons.Down, Abilities.Magnet | Abilities.Slowdown)
                 }) {
            _lab.Tap(way);
            _lab.Tap(PadButtons.A);
            Assert.Equal(after, _lab.Lab.Abilities);
            Assert.NotNull(_lab.Lab.View.Menu);
        }

        _lab.Desktop.Others.Add(new OpenWindow(7, "Mail"));
        _lab.Tap(PadButtons.View);
        Assert.Null(_lab.Lab.View.Menu);
        _lab.Idle(0.3);
        Assert.Empty(_lab.Log);
        _lab.Tap(PadButtons.View);
        Assert.Equal("window:7", _lab.Lab.View.Menu?.Layout.Actions[0]);
    }

    [Fact]
    public void TheOtherThumbCanPointWhileViewIsHeldAndNothingScrolls() {
        var commands = new List<LabCommand>();
        _lab.Lab.CommandRequested += commands.Add;
        foreach (var (x, y) in new[] { (-1f, 0f), (0.7f, -0.7f), (-0.7f, -0.7f), (0.7f, 0.7f), (-0.7f, 0.7f) }) {
            _lab.Hold(new PadState { Buttons = PadButtons.View }, 0.05);
            _lab.Hold(new PadState { Buttons = PadButtons.View, RightStick = new Vector2(x, y) }, 0.1);
            _lab.Hold(new PadState { RightStick = new Vector2(x, y) }, 0.1);
            _lab.Idle(0.1);
        }

        Assert.Equal(
            [
                LabCommand.Calibrate, LabCommand.NextConfiguration, LabCommand.PreviousConfiguration,
                LabCommand.ToggleApp,
                LabCommand.ToggleDeveloperView
            ], commands
        );
        Assert.Empty(_lab.Log);
        Assert.Null(_lab.Lab.View.Menu);
    }

    [Fact]
    public void TheMovementMenuAlsoOpensInPadShiftsOwnWindowAndTheQuickMenuDoesNot() {
        var commands = new List<AppCommand>();
        _lab.Lab.AppCommandRequested += commands.Add;
        _lab.Lab.IsAppInFront = true;
        _lab.Idle(0.05);
        _lab.Hold(new PadState { Buttons = PadButtons.View }, 0.5);
        _lab.Idle(0.1);
        Assert.True(_lab.Lab.View.Menu is { IsMovement: true });
        _lab.Tap(PadButtons.B);
        Assert.Null(_lab.Lab.View.Menu);
        Assert.Empty(commands);
        _lab.Hold(Menu(), 0.5);
        _lab.Idle(0.1);
        Assert.Null(_lab.Lab.View.Menu);
        Assert.Equal([AppCommand.Controllers], commands);
    }

    [Fact]
    public void TheStopGestureOpensNothing() {
        foreach (var first in new[] { PadButtons.View, PadButtons.Menu }) {
            _lab.Hold(new PadState { Buttons = first }, 0.05);
            _lab.Hold(new PadState { Buttons = PadButtons.View | PadButtons.Menu }, 0.7);
            Assert.Null(_lab.Lab.View.Menu);
            _lab.Idle(0.5);
            Assert.Null(_lab.Lab.View.Menu);
            Assert.Empty(_lab.Log);
        }
    }

    [Fact]
    public void ViewCanHaveItsOwnHoldAndDoubleTap() {
        var ran = new List<string>();
        _lab.Lab.ActionRequested += ran.Add;
        _lab.Lab.Settings = LabSettings.Default with {
            Controls = ControlMap.Default
                                 .WithGesture(new PadGesture(GestureKind.Hold, PadControl.View), "user:action/01")
                                 .WithGesture(new PadGesture(GestureKind.DoubleTap, PadControl.View), "user:action/02")
        };
        _lab.Desktop.Others.Add(new OpenWindow(7, "Mail"));
        _lab.Idle(0.05);
        _lab.Hold(new PadState { Buttons = PadButtons.View }, 0.8);
        _lab.Idle(0.4);
        _lab.Tap(PadButtons.View);
        _lab.Tap(PadButtons.View);
        _lab.Idle(0.4);
        Assert.Equal(["user:action/01", "user:action/02"], ran);
        Assert.Empty(_lab.Log);
        Assert.Null(_lab.Lab.View.Menu);
        _lab.Tap(PadButtons.View);
        _lab.Idle(0.4);
        Assert.Equal("window:7", _lab.Lab.View.Menu?.Layout.Actions[0]);
    }

    [Theory]
    [InlineData(0, -1, "VolumeUp")]
    [InlineData(0.7f, -0.7f, "PlayPause")]
    [InlineData(1, 0, "NextTrack")]
    [InlineData(0.7f, 0.7f, "Screenshot")]
    [InlineData(0, 1, "VolumeDown")]
    [InlineData(-0.7f, 0.7f, "ShowDesktop")]
    [InlineData(-1, 0, "PreviousTrack")]
    public void AFlickRunsOnceBeforeTheMenuIsDrawnAndNeverMovesThePointer(float x, float y, string key) {
        var start = _lab.Desktop.PointerPosition;
        _lab.Hold(Menu(), 0.03);
        _lab.Hold(Menu(x, y), 0.06);
        Assert.Null(_lab.Lab.View.Menu);

        // The stick is still tilted after the button is let go.
        _lab.Hold(Stick(x, y), 0.3);
        Assert.Equal([key], _lab.Log);
        Assert.Equal(start, _lab.Desktop.PointerPosition);
        _lab.Idle(0.05);
        _lab.Hold(Stick(x, y), 0.1);
        Assert.NotEqual(start, _lab.Desktop.PointerPosition);
    }

    [Fact]
    public void AStickThatSpringsBackFirstStillCountsButTheMiddleCancels() {
        _lab.Hold(Menu(1), 0.1);
        _lab.Hold(Menu(), 0.1);
        _lab.Idle(0.05);
        Assert.Equal(["NextTrack"], _lab.Log);
        _lab.Hold(Menu(1), 0.1);
        _lab.Hold(Menu(), 0.4);
        _lab.Idle(0.05);
        Assert.Equal(["NextTrack"], _lab.Log);
    }

    [Theory]
    [InlineData(PadButtons.B)]
    [InlineData(PadButtons.LeftBumper)]
    [InlineData(PadButtons.View)]
    public void AnotherButtonCancelsAndDoesNothingElse(PadButtons cancel) {
        _lab.Hold(Menu(1), 0.3);
        _lab.Hold(Menu(1, 0, cancel), 0.1);
        _lab.Hold(Stick(1, 0), 0.05);
        _lab.Idle(0.6);
        Assert.Empty(_lab.Log);
    }

    [Fact]
    public void ADPadChoiceStaysAndDiagonalsWork() {
        _lab.Hold(Menu(0, 0, PadButtons.Up), 0.05);
        _lab.Hold(Menu(0, 0, PadButtons.Up | PadButtons.Right), 0.05);
        _lab.Hold(Menu(0, 0, PadButtons.Right), 0.03);
        _lab.Hold(Menu(), 1);
        _lab.Idle(0.05);
        Assert.Equal(["PlayPause"], _lab.Log);
    }

    [Fact]
    public void VolumeGoesOnWhileItStaysChosen() {
        _lab.Hold(Menu(0, -1), 1);
        var count = _lab.Log.Count;
        Assert.InRange(count, 5, 8);
        _lab.Idle(0.1);
        Assert.Equal(count, _lab.Log.Count);
    }

    [Fact]
    public void ItCanStayOpenSoNothingHasToBeHeld() {
        _lab.Lab.Settings = LabSettings.Default with {
            Controls = ControlMap.Default.WithAction(PadControl.LeftPaddle1, BuiltInActions.QuickMenu)
        };
        Open();
        _lab.Hold(Stick(1, 0), 0.1);
        _lab.Idle(1);
        Assert.True(_lab.Lab.View.Menu is { Chosen: 2, StaysOpen: true });

        // Pulling RT runs the choice and must not click as well.
        _lab.Hold(new PadState { RightTrigger = 1 }, 0.2);
        _lab.Idle(0.1);
        Assert.Equal(["NextTrack"], _lab.Log);
        Assert.Null(_lab.Lab.View.Menu);
        Open();
        _lab.Tap(PadButtons.B);
        Assert.Null(_lab.Lab.View.Menu);
        Assert.Equal(["NextTrack"], _lab.Log);

        void Open() {
            _lab.Hold(new PadState { Extras = PadControls.BitOf(PadControl.LeftPaddle1) }, 0.05);
            _lab.Idle(0.05);
        }
    }

    [Fact]
    public void AStickInUseKeepsMovingThePointer() {
        _lab.Hold(Stick(1, 0), 0.1);
        var before = _lab.Desktop.PointerPosition.X;
        _lab.Hold(Menu(1), 0.1);
        Assert.True(_lab.Desktop.PointerPosition.X > before);
        _lab.Idle(0.05);
        Assert.Equal(["StartMenu"], _lab.Log);
    }

    [Fact]
    public void ActionsOfTheMenuReachTheAppOrTheSession() {
        var asked = new List<string>();
        _lab.Lab.ActionRequested += asked.Add;
        _lab.Lab.Settings = LabSettings.Default with {
            Menu = QuickMenuLayout.Default.With(0, "user:action/00ff").With(2, BuiltInActions.Keyboard).With(4, null)
        };
        Flick(0, -1);
        Flick(0, 1);
        Flick(-0.7f, -0.7f);
        Assert.Equal(["user:action/00ff", BuiltInActions.MuteMicrophone], asked);
        Flick(1, 0);
        Assert.NotNull(_lab.Lab.View.Keyboard);
        Assert.Empty(_lab.Log);

        void Flick(float x, float y) {
            _lab.Hold(Menu(x, y), 0.1);
            _lab.Idle(0.05);
        }
    }

    [Fact]
    public void AFlickToASliceOpensTheSecondWheelWhichRunsItsOwnActions() {
        _lab.Lab.Settings = LabSettings.Default with {
            Menu = QuickMenuLayout.Default.With(0, BuiltInActions.SecondMenu)
        };
        var up = new PadState { Buttons = PadButtons.Menu, LeftStick = -Vector2.UnitY };
        _lab.Hold(new PadState { Buttons = PadButtons.Menu }, 0.05);
        _lab.Hold(up, 0.1);
        _lab.Hold(up with { Buttons = PadButtons.None }, 0.1);
        Assert.Same(QuickMenuLayout.SecondDefault, _lab.Lab.View.Menu?.Layout);
        Assert.Null(_lab.Lab.View.Menu!.Chosen);
        _lab.Idle(0.1);
        _lab.Hold(new PadState { LeftStick = Vector2.UnitY }, 0.1);
        _lab.Tap(PadButtons.A);
        Assert.Equal(["Paste"], _lab.Log);
        Assert.Null(_lab.Lab.View.Menu);
    }

    [Fact]
    public void UnpluggingClosesItWithoutRunningAnything() {
        _lab.Hold(Menu(1), 0.3);
        _lab.Hold(null, 0.1);
        _lab.Idle(0.1);
        Assert.Empty(_lab.Log);
        Assert.Null(_lab.Lab.View.Menu);
    }
}
