using System.Numerics;
using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Core.Tests.Fixtures;

namespace PadShift.Core.Tests.Session;

public class WheelsTests {
    private readonly FakeDesktop _desktop = new();
    private readonly QuickMenu _menu = new();
    private readonly List<string> _said = [];
    private readonly Wheels _wheels;

    public WheelsTests() {
        _wheels = new Wheels(_desktop, _menu, _said.Add);
    }

    private void Show() {
        _menu.Update(new LayerArbiter(), Vector2.Zero, Vector2.Zero, false, true, null, 1, 0.2);
    }

    [Fact]
    public void TheWheelNamesOpenWindowsAndGoesToTheChosenOne() {
        _desktop.Others.AddRange([new OpenWindow(7, "Mail"), new OpenWindow(9, "Music")]);
        Assert.True(_wheels.Do(BuiltInActions.OpenWindows, LabSettings.Default, 0));
        Show();
        var view = _menu.View!;
        Assert.Equal(["Mail", "Music"], view.Layout.Actions.OfType<string>().Select(a => view.Names![a]));
        Assert.True(_wheels.Do(view.Layout.Actions[1]!, LabSettings.Default, 1));
        Assert.Equal(9, _desktop.Shown);
    }

    [Fact]
    public void ATapOnViewOpensTheWheelAndOnceMoreClosesIt() {
        var lab = new SessionHarness();
        lab.Desktop.Others.AddRange([new OpenWindow(7, "Mail"), new OpenWindow(9, "Music")]);
        lab.Tap(PadButtons.View);
        Assert.NotNull(lab.Lab.View.Menu);
        lab.Tap(PadButtons.View);
        Assert.Null(lab.Lab.View.Menu);
        lab.Tap(PadButtons.View);
        lab.Hold(new PadState { LeftStick = Vector2.Normalize(new Vector2(1, -1)) }, 0.1);
        lab.Tap(PadButtons.A);
        Assert.Equal(9, lab.Desktop.Shown);
        Assert.Null(lab.Lab.View.Menu);
        Assert.Empty(lab.Log);
    }

    [Fact]
    public void AnOwnWheelOpensAndRunsWhatIsChosen() {
        var lab = new SessionHarness();
        var ran = new List<string>();
        lab.Lab.ActionRequested += id => {
            if (id == "user:action/wheel")
                lab.Lab.Wheels.Open(QuickMenuLayout.Parse("user:action/up - - - - - - -")!);
            else ran.Add(id);
        };
        lab.Lab.Do("user:action/wheel");
        lab.Hold(new PadState { LeftStick = new Vector2(0, -1) }, 0.1);
        lab.Tap(PadButtons.A);
        Assert.Equal(["user:action/up"], ran);
        Assert.Null(lab.Lab.View.Menu);
    }

    [Theory]
    [InlineData("- - - - - - - -", true)]
    [InlineData("padshift:copy - - - - - - user:action/1", true)]
    [InlineData("- - - - - - -", false)]
    [InlineData("- - - - - - - - -", false)]
    [InlineData("calc - - - - - - -", false)]
    [InlineData("", false)]
    public void OnlyEightPlacesAreAWheel(string text, bool isOne) {
        Assert.Equal(isOne ? text : null, QuickMenuLayout.Parse(text)?.ToString());
    }

    [Fact]
    public void WithoutOtherWindowsItSaysSo() {
        _wheels.Do(BuiltInActions.OpenWindows, LabSettings.Default, 0);
        Assert.False(_menu.IsOpen);
        Assert.Single(_said);
    }

    [Fact]
    public void AProfileCannotNameAWindow() {
        Assert.False(BuiltInActions.IsActionId(Wheels.WindowPrefix + "7"));
    }
}
