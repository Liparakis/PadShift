using System.Numerics;
using PadShift.Core.Actions;
using PadShift.Core.Geometry;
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
        Assert.Equal(["Mail", "Music"], view.Layout.Actions.OfType<string>().Select(a => view.Windows![a].Name));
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
    public void TheWindowUsedLastIsChosenAlready() {
        var lab = new SessionHarness();
        lab.Desktop.Others.AddRange([new OpenWindow(7, "Mail"), new OpenWindow(9, "Music")]);
        lab.Tap(PadButtons.View);
        Assert.Equal(0, lab.Lab.View.Menu?.Chosen);
        lab.Tap(PadButtons.A);
        Assert.Equal(7, lab.Desktop.Shown);
    }

    [Theory]
    [InlineData(1200, 200, 1800, 800, 1500, 500)]
    [InlineData(400, 400, 1800, 800, 500, 500)]
    public void ThePointerComesAlongUnlessItIsThereAlready(int left, int top, int right, int bottom, int x, int y) {
        Choose(7);
        Assert.Equal(new Vector2(500, 500), _wheels.Follow(0.1));

        // On its way back from the taskbar.
        _desktop.Window = new ActiveWindow(7, new PixelRect(-32000, -32000, -31840, -31972), false);
        Assert.Equal(new Vector2(500, 500), _wheels.Follow(0.2));

        _desktop.Window = new ActiveWindow(7, new PixelRect(left, top, right, bottom), false);
        Assert.Equal(new Vector2(x, y), _wheels.Follow(0.3));

        // Only once.
        _desktop.PointerPosition = new Vector2(10, 10);
        Assert.Equal(new Vector2(10, 10), _wheels.Follow(0.4));
    }

    [Theory]
    [InlineData(540, 0.1)]
    [InlineData(500, 1.1)]
    public void ThePointerStaysWhenTheUserMovedItOrTheAppIsLate(int x, double now) {
        Choose(7);
        _desktop.PointerPosition = new Vector2(x, 500);
        _desktop.Window = new ActiveWindow(7, new PixelRect(1200, 200, 1800, 800), false);
        Assert.Equal(new Vector2(x, 500), _wheels.Follow(now));
    }

    private void Choose(long window) {
        _wheels.Do(Wheels.WindowPrefix + window, LabSettings.Default, 0);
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
