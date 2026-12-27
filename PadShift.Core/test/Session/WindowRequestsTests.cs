using PadShift.Core.Actions;
using PadShift.Core.Session;
using PadShift.Core.Tests.Fixtures;

namespace PadShift.Core.Tests.Session;

public class WindowRequestsTests {
    private readonly FakeDesktop _desktop = new();
    private readonly List<string> _done = [];
    private readonly WindowRequests _requests;

    public WindowRequestsTests() {
        _requests = new WindowRequests(_desktop, _done.Add);
    }

    [Fact]
    public void TheAppBehindComesToTheFrontFirst() {
        _desktop.Others.Add(new OpenWindow(7, "Notes"));
        _requests.Ask("padshift:copy", true);
        _requests.Update(SessionState.Running, 1);
        Assert.Equal(7, _desktop.Shown);
        Assert.Empty(_done);
        _requests.Update(SessionState.Running, 1.4);
        _requests.Update(SessionState.Running, 2);
        Assert.Equal(["padshift:copy"], _done);
    }

    [Fact]
    public void WhatIsForTheWholeComputerRunsAtOnceAndWithoutAController() {
        _desktop.Others.Add(new OpenWindow(7, "Notes"));
        _requests.Ask("padshift:volume_up", false);
        _requests.Update(SessionState.NoController, 1);
        Assert.Equal(["padshift:volume_up"], _done);
        Assert.Equal(0, _desktop.Shown);
    }

    [Theory]
    [InlineData(SessionState.Stopped)]
    [InlineData(SessionState.Silent)]
    public void NothingRunsLaterThatWasAskedForWhilePadShiftRests(SessionState state) {
        _requests.Ask("padshift:volume_up", false);
        _requests.Update(state, 1);
        _requests.Update(SessionState.Running, 2);
        Assert.Empty(_done);
    }

    [Fact]
    public void WheelsNeedAControllerAndKeysDoNot() {
        Assert.True(WindowRequests.NeedsController(BuiltInActions.QuickMenu));
        Assert.False(WindowRequests.NeedsController("padshift:copy"));
    }

    [Fact]
    public void OnlyWhatActsOnAnAppNeedsOne() {
        Assert.True(Is("padshift:copy"));
        Assert.True(Is(BuiltInActions.CloseWindow));
        Assert.False(Is("padshift:play_pause"));
        Assert.False(Is(BuiltInActions.StartMenu));
        Assert.False(Is(BuiltInActions.NextProfile));

        static bool Is(string id) {
            return WindowRequests.IsForApp(BuiltInActions.Find(id)!);
        }
    }
}
