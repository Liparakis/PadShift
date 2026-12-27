using PadShift.Core.Input;
using PadShift.Core.Session;

namespace PadShift.Core.Tests.Session;

public class OutsideRequestsTests
{
    private readonly OutsideRequests _requests = new();

    [Fact]
    public void ItIsHeldUntilTheFirstButtonIsLetGo()
    {
        _requests.Update(new PadState { Buttons = PadButtons.Y | PadButtons.LeftBumper });
        _requests.Start();
        _requests.Update(new PadState { Buttons = PadButtons.Y | PadButtons.LeftBumper | PadButtons.A });
        Assert.True(_requests.IsHeld);
        _requests.Update(new PadState { Buttons = PadButtons.Y });
        Assert.False(_requests.IsHeld);
        _requests.Update(new PadState { Buttons = PadButtons.Y | PadButtons.LeftBumper });
        Assert.False(_requests.IsHeld);
    }

    [Fact]
    public void ATriggerCountsAsAButtonAndNothingIsNotHeld()
    {
        _requests.Start();
        Assert.False(_requests.IsHeld);
        _requests.Update(new PadState { RightTrigger = 1 });
        _requests.Start();
        Assert.True(_requests.IsHeld);
        _requests.Update(default);
        Assert.False(_requests.IsHeld);
    }

    [Fact]
    public void WhatWasPostedIsDoneOnceOrForgotten()
    {
        var done = 0;
        _requests.Post(() => done++);
        _requests.Update(default);
        _requests.DoPosted();
        _requests.Update(default);
        _requests.DoPosted();
        Assert.Equal(1, done);

        _requests.Post(() => done++);
        _requests.Update(default);
        _requests.Update(default);
        _requests.DoPosted();
        Assert.Equal(1, done);
    }
}
