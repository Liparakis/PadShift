using System.Numerics;
using PadShift.Core.Input;
using PadShift.Core.Settings;
using PadShift.Core.Tests.Fixtures;
using PadShift.Core.Typing;

namespace PadShift.Core.Tests.Typing;

public class KeyboardOptionsTests {
    private static SessionHarness Options(KeyboardStyle style = KeyboardStyle.OneByOne) {
        var lab = new SessionHarness(Abilities.Jumps);
        lab.Lab.KeyboardChoice = KeyboardChoice.Default with { Style = style };
        lab.Tap(PadButtons.Y);
        lab.Tap(PadButtons.View);
        Assert.Equal(KeyboardOption.Edit, lab.Lab.View.Keyboard!.Option);
        lab.Tap(PadButtons.Down);
        Assert.Equal(KeyboardOption.Style, lab.Lab.View.Keyboard!.Option);
        lab.Log.Clear();
        return lab;
    }

    private static void Push(SessionHarness lab, float x, float y) {
        lab.Hold(new PadState { LeftStick = new Vector2(x, y) }, 0.05);
        lab.Idle(0.05);
    }

    [Fact]
    public void TheStickPicksStyleAndSpeedWithoutHoldingAnything() {
        var lab = Options();
        Push(lab, 1, 0);
        Push(lab, 0, 1);
        Push(lab, -1, 0);
        Assert.Equal(
            new KeyboardChoice(KeyboardStyle.TwoSticks, KeyboardChoice.Default.StickSpeed - 1), lab.Lab.KeyboardChoice
        );
        for (var i = 0; i < 20; i++) lab.Tap(PadButtons.Right);
        Assert.Equal(KeyboardChoice.Fastest, lab.Lab.KeyboardChoice.StickSpeed);
        lab.Tap(PadButtons.Up);
        for (var i = 0; i < 5; i++) lab.Tap(PadButtons.Right);
        Assert.Equal(KeyboardStyle.Radial, lab.Lab.KeyboardChoice.Style);
        Assert.Empty(lab.Log);
    }

    [Theory]
    [InlineData(PadButtons.View)]
    [InlineData(PadButtons.A)]
    [InlineData(PadButtons.B)]
    public void ClosingTheOptionsGoesBackToTypingAndTypesNothing(PadButtons button) {
        var lab = Options(KeyboardStyle.TwoSticks);
        lab.Hold(new PadState { LeftTrigger = 1, RightTrigger = 1 }, 0.05);
        lab.Hold(new PadState { LeftTrigger = 1, RightTrigger = 1, Buttons = button }, 0.05);
        lab.Hold(new PadState { LeftTrigger = 1, RightTrigger = 1 }, 0.05);
        lab.Idle(0.05);
        Assert.NotNull(lab.Lab.View.Keyboard);
        Assert.Null(lab.Lab.View.Keyboard!.Option);
        Assert.Empty(lab.Log);
        lab.Hold(new PadState { LeftTrigger = 1 }, 0.05);
        Assert.Equal(["type d"], lab.Log);
    }

    [Fact]
    public void TheRightStickMovesTheKeyboardFromWhereItIsAndItStaysThere() {
        var lab = Options();
        var start = lab.Lab.View.Keyboard!.Place;
        Assert.Null(lab.Lab.KeyboardChoice.Place);
        lab.Hold(new PadState { RightStick = new Vector2(1, 0) });
        Assert.InRange(Vector2.Distance(start, lab.Lab.View.Keyboard!.Place), 0, 0.05f);
        lab.Hold(new PadState { RightStick = new Vector2(1, 0) }, 3);
        Assert.Equal(new Vector2(1, start.Y), lab.Lab.View.Keyboard!.Place);
        Assert.Empty(lab.Log);

        lab.Idle(0.05);
        lab.Tap(PadButtons.B);
        lab.Tap(PadButtons.B);
        Assert.Null(lab.Lab.View.Keyboard);
        lab.Tap(PadButtons.Y);
        Assert.Equal(new Vector2(1, start.Y), lab.Lab.View.Keyboard!.Place);
        lab.Tap(PadButtons.View);
        lab.Tap(PadButtons.RightStick);
        Assert.Equal(start, lab.Lab.View.Keyboard!.Place);
        Assert.Null(lab.Lab.KeyboardChoice.Place);
    }

    [Fact]
    public void AStickStillHeldFromTypingDoesNotChangeTheOptions() {
        var lab = new SessionHarness(Abilities.Jumps);
        lab.Tap(PadButtons.Y);
        var push = new PadState { LeftStick = new Vector2(1, 0) };
        lab.Hold(push, 0.05);
        lab.Hold(push with { Buttons = PadButtons.View }, 0.05);
        lab.Hold(push, 1);
        Assert.NotNull(lab.Lab.View.Keyboard!.Option);
        Assert.Equal(KeyboardChoice.Default, lab.Lab.KeyboardChoice);
    }

    [Fact]
    public void SizeAndOpacityHaveLimits() {
        var lab = Options();
        lab.Tap(PadButtons.Down);
        for (var i = 0; i < 20; i++) lab.Tap(PadButtons.Right);
        lab.Tap(PadButtons.Down);
        for (var i = 0; i < 20; i++) lab.Tap(PadButtons.Left);
        Assert.Equal(
            (KeyboardChoice.Largest, KeyboardChoice.FaintestOpacity),
            (lab.Lab.KeyboardChoice.Size, lab.Lab.KeyboardChoice.Opacity)
        );
        Assert.Empty(lab.Log);
    }

    [Fact]
    public void CreateAndCrossPasteAndGoBackToTyping() {
        var lab = new SessionHarness(Abilities.Jumps);
        lab.Tap(PadButtons.Y);
        lab.Log.Clear();
        lab.Tap(PadButtons.View);
        lab.Tap(PadButtons.A);
        Assert.Equal(["Paste"], lab.Log);
        Assert.Null(lab.Lab.View.Keyboard!.Option);
        lab.Tap(PadButtons.View);
        for (var i = 0; i < 9; i++) lab.Tap(PadButtons.Left);
        lab.Tap(PadButtons.A);
        Assert.Equal(["Paste", "Copy"], lab.Log);
    }

    [Fact]
    public void TheOptionsAreClosedTheNextTimeTheKeyboardOpens() {
        var lab = Options();
        lab.Hold(null, 0.05);
        lab.Idle(0.1);
        lab.Tap(PadButtons.Y);
        Assert.Null(lab.Lab.View.Keyboard!.Option);
    }
}
