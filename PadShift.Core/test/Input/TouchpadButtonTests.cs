using PadShift.Core.Input;

namespace PadShift.Core.Tests.Input;

public class TouchpadButtonTests {
    private static readonly PadState Pressed = new() { Extras = PadControls.BitOf(PadControls.Touchpad) };
    private readonly TouchpadButton _button = new();

    [Theory]
    [InlineData(0.1f, PadButtons.A)]
    [InlineData(0.9f, PadButtons.X)]
    [InlineData(null, PadButtons.A)]
    public void EachHalfClicksLikeALaptop(float? finger, PadButtons expected) {
        var read = _button.Read(Pressed, ControlMap.Default, finger);
        Assert.Equal(expected, new ControlRemapper().Apply(read, ControlMap.Default).Buttons);
    }

    [Fact]
    public void AFingerThatSlidesOnKeepsItsHalf() {
        _button.Read(Pressed, ControlMap.Default, 0.2f);
        Assert.True(_button.Read(Pressed, ControlMap.Default, 0.8f).IsDown(PadControls.TouchpadLeft));
        _button.Read(default, ControlMap.Default, 0.8f);
        Assert.True(_button.Read(Pressed, ControlMap.Default, 0.8f).IsDown(PadControls.TouchpadRight));
    }

    [Fact]
    public void ATouchpadThatWasSetUpAsOneButtonStaysOne() {
        var map = ControlMap.Default.WithAction(PadControls.Touchpad, "padshift:copy");
        var read = _button.Read(Pressed, map, 0.9f);
        Assert.True(read.IsDown(PadControls.Touchpad));
        Assert.False(read.IsDown(PadControls.TouchpadRight));
    }

    [Fact]
    public void AnActionTakesThePlaceOfTheClick() {
        var map = ControlMap.Default.WithAction(PadControls.TouchpadLeft, "padshift:copy");
        var remapper = new ControlRemapper();
        Assert.Equal(
            PadButtons.None,
            remapper.Apply(_button.Read(Pressed, map, 0.1f), map, mayRun: true, mayReplace: true).Buttons
        );
        Assert.Equal(["padshift:copy"], remapper.Started);
    }

    [Fact]
    public void TheHalvesHaveNamesThatAreFoundAgain() {
        foreach (var half in new[] { PadControls.TouchpadLeft, PadControls.TouchpadRight })
            Assert.Equal(half, PadControls.Find(PadControls.IdOf(half)));
        Assert.Equal("extra_122", PadControls.IdOf(PadControls.TouchpadLeft));
        Assert.Equal("extra_123", PadControls.IdOf(PadControls.TouchpadRight));
        Assert.Equal("extra_124", PadControls.IdOf(PadControls.Touchpad));
    }
}
