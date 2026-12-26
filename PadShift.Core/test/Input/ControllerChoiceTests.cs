using PadShift.Core.Input;

namespace PadShift.Core.Tests.Input;

public class ControllerChoiceTests
{
    private readonly ControllerChoice _choice = new();

    [Fact]
    public void TheOneThatIsPressedTakesOverOnlyWhileTheOtherRests()
    {
        Assert.True(_choice.Connect(1, false));
        Assert.False(_choice.Connect(2, false));
        Assert.False(_choice.Press(2, isActiveAtRest: false));
        Assert.Equal(1u, _choice.Active);
        Assert.True(_choice.Press(2, isActiveAtRest: true));
        Assert.False(_choice.Press(2, isActiveAtRest: true));
        Assert.Equal(2u, _choice.Active);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACopyFromSteamNeverTakesOverFromTheRealOne(bool isCopyFirst)
    {
        _choice.Connect(isCopyFirst ? 9u : 1u, isCopyFirst);
        _choice.Connect(isCopyFirst ? 1u : 9u, !isCopyFirst);
        Assert.Equal(1u, _choice.Active);
        Assert.False(_choice.Press(9, isActiveAtRest: true));
        Assert.Equal(1u, _choice.Active);
    }

    [Fact]
    public void UnpluggingGoesOnWithARealOneFirstAndACopyLast()
    {
        _choice.Connect(1, false);
        _choice.Connect(9, true);
        _choice.Connect(2, false);
        Assert.False(_choice.Disconnect(7));
        Assert.True(_choice.Disconnect(1));
        Assert.Equal(2u, _choice.Active);
        Assert.True(_choice.Disconnect(2));
        Assert.Equal(9u, _choice.Active);
        Assert.True(_choice.Disconnect(9));
        Assert.Null(_choice.Active);
        Assert.False(_choice.Press(9, isActiveAtRest: true));
    }
}
