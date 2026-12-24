using System.Numerics;
using PadShift.Core.Input;
using PadShift.Core.Settings;
using PadShift.Core.Tests.Fixtures;

namespace PadShift.Core.Tests.Input;

public class GestureTests
{
    private const string Mine = "user:action/00ff";
    private const string Other = "user:action/00aa";
    private static readonly PadGesture HoldB = new(GestureKind.Hold, PadControl.B);
    private static readonly PadGesture TwiceB = new(GestureKind.DoubleTap, PadControl.B);
    private static readonly PadGesture BWithX = PadGesture.Together(PadControl.X, PadControl.B);

    private static (SessionHarness Lab, List<string> Ran) Start(ControlMap map)
    {
        var lab = new SessionHarness(Abilities.None);
        var ran = new List<string>();
        lab.Lab.ActionRequested += ran.Add;
        lab.Lab.Settings = LabSettings.Default with { Controls = map };
        lab.Idle(0.05);
        return (lab, ran);
    }

    private static (SessionHarness Lab, List<string> Ran) Start(params (PadGesture Gesture, string Action)[] gestures) =>
        Start(gestures.Aggregate(ControlMap.Default, (m, g) => m.WithGesture(g.Gesture, g.Action)));

    [Theory]
    [InlineData(PadControl.X, "Copy", "Secondary down,Secondary up")]
    [InlineData(PadControl.Y, "Paste", "")]
    [InlineData(PadControl.RightBumper, "NewTab", "NextTab")]
    [InlineData(PadControl.LeftStickClick, "ShowDesktop", "")]
    [InlineData(PadControl.RightStickClick, "FullScreen", "Middle down,Middle up")]
    public void TheUsualHoldAndTheTapNeverBothHappenAndTheUserCanReplaceTheHold(PadControl control, string held, string tapped)
    {
        var press = new PadState { Buttons = PadControls.ButtonOf(control) };
        var (lab, ran) = Start(ControlMap.Default);
        lab.Hold(press, 1);
        lab.Idle(0.2);
        Assert.Equal([held], lab.Log);
        Assert.Null(lab.Lab.View.Keyboard);
        lab.Log.Clear();
        lab.Hold(press, 0.1);
        lab.Idle(0.2);
        Assert.Equal(tapped, string.Join(",", lab.Log));
        Assert.Equal(control == PadControl.Y, lab.Lab.View.Keyboard is not null);
        Assert.Empty(ran);

        (lab, ran) = Start((new PadGesture(GestureKind.Hold, control), Mine));
        lab.Hold(press, 1);
        lab.Idle(0.2);
        Assert.Equal([Mine], ran);
        Assert.Empty(lab.Log);
    }

    [Fact]
    public void UsualHoldsStayOutOfTypingAndTheWindowControls()
    {
        var (lab, _) = Start(ControlMap.Default);
        lab.Hold(new PadState { Buttons = PadButtons.LeftBumper | PadButtons.Y }, 1);
        lab.Idle(0.2);
        Assert.Equal(["maximize"], lab.Log);
        lab.Log.Clear();
        lab.Hold(new PadState { Buttons = PadButtons.Y }, 0.1);
        lab.Idle(0.1);
        Assert.NotNull(lab.Lab.View.Keyboard);
        lab.Hold(new PadState { Buttons = PadButtons.X }, 1);
        lab.Idle(0.1);
        Assert.DoesNotContain("Copy", lab.Log);
        Assert.True(lab.Log.Count > 3);
    }

    [Fact]
    public void AHoldRunsOnceAndAShortPressDoesTheUsualJob()
    {
        var (lab, ran) = Start((HoldB, Mine));
        lab.Hold(new PadState { Buttons = PadButtons.B }, 2);
        lab.Idle(0.5);
        Assert.Equal([Mine], ran);
        Assert.Empty(lab.Log);
        lab.Tap(PadButtons.B);
        lab.Idle(0.1);
        Assert.Equal([Mine], ran);
        Assert.Equal(["Back down", "Back up"], lab.Log);
    }

    [Fact]
    public void TwoTapsRunItOnceAndOneTapStillWorksALittleLater()
    {
        var (lab, ran) = Start((TwiceB, Mine));
        lab.Tap(PadButtons.B);
        lab.Tap(PadButtons.B);
        lab.Idle(0.5);
        Assert.Equal([Mine], ran);
        Assert.Empty(lab.Log);
        lab.Tap(PadButtons.B);
        Assert.Empty(lab.Log);
        lab.Idle(0.4);
        Assert.Equal(["Back down", "Back up"], lab.Log);
        lab.Tap(PadButtons.B);
        lab.Idle(0.4);
        Assert.Equal([Mine], ran);
        Assert.Equal(4, lab.Log.Count);
    }

    [Fact]
    public void DraggingStillWorksOnATriggerWithADoubleTap()
    {
        var (lab, ran) = Start((new PadGesture(GestureKind.DoubleTap, PadControl.RightTrigger), Mine));
        foreach (var pull in new[] { 0.2f, 0.45f, 0.9f }) lab.Hold(new PadState { RightTrigger = pull }, 0.02);
        lab.Hold(new PadState { RightTrigger = 1 }, 0.6);
        Assert.Equal(["Primary down"], lab.Log);
        lab.Idle(0.6);
        Assert.Equal(["Primary down", "Primary up"], lab.Log);
        Assert.Empty(ran);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(0.05, true)]
    [InlineData(0.3, false)]
    public void TwoButtonsRunTheirActionOnlyWhenPressedTogether(double gap, bool isTogether)
    {
        foreach (var (first, second) in new[] { (PadButtons.B, PadButtons.RightBumper), (PadButtons.RightBumper, PadButtons.B) })
        {
            var (lab, ran) = Start((PadGesture.Together(PadControl.B, PadControl.RightBumper), Mine));
            if (gap > 0) lab.Hold(new PadState { Buttons = first }, gap);
            lab.Hold(new PadState { Buttons = first | second }, 0.6);
            lab.Hold(new PadState { Buttons = second }, 0.1);
            lab.Idle(0.3);
            Assert.Equal(isTogether ? [Mine] : [], ran);
            Assert.Equal(isTogether, lab.Log.Count == 0);
        }
    }

    [Fact]
    public void OneButtonCanHaveAllOfThem()
    {
        var (lab, ran) = Start((HoldB, "user:action/01"), (TwiceB, "user:action/02"), (BWithX, "user:action/03"));
        lab.Hold(new PadState { Buttons = PadButtons.B }, 0.6);
        lab.Idle(0.4);
        lab.Tap(PadButtons.B);
        lab.Tap(PadButtons.B);
        lab.Idle(0.4);
        lab.Tap(PadButtons.B | PadButtons.X);
        lab.Idle(0.4);
        Assert.Equal(["user:action/01", "user:action/02", "user:action/03"], ran);
        Assert.Empty(lab.Log);
        lab.Tap(PadButtons.B);
        lab.Idle(0.4);
        Assert.Equal(["Back down", "Back up"], lab.Log);
    }

    [Fact]
    public void ATapGoesToTheActionOfThePlainPress()
    {
        var (lab, ran) = Start(ControlMap.Default.WithAction(PadControl.B, Other).WithGesture(TwiceB, Mine));
        lab.Tap(PadButtons.B);
        lab.Idle(0.4);
        lab.Tap(PadButtons.B);
        lab.Tap(PadButtons.B);
        lab.Idle(0.4);
        Assert.Equal([Other, Mine], ran);
        Assert.Empty(lab.Log);
    }

    [Fact]
    public void ExtraButtonsHaveGesturesToo()
    {
        var extra = PadControls.Extra(3);
        var (lab, ran) = Start(ControlMap.Default.Assign(extra, PadControl.B).WithGesture(new PadGesture(GestureKind.Hold, extra), Mine));
        lab.Hold(new PadState { Extras = PadControls.BitOf(extra) }, 0.6);
        lab.Idle(0.1);
        lab.Hold(new PadState { Extras = PadControls.BitOf(extra) }, 0.05);
        lab.Idle(0.1);
        Assert.Equal([Mine], ran);
        Assert.Equal(["Back down", "Back up"], lab.Log);
    }

    [Fact]
    public void NothingHappensLaterWhenTheControllerIsGoneOrPadShiftComesToTheFront()
    {
        foreach (var isGone in new[] { true, false })
        {
            foreach (var letGo in new[] { true, false })
            {
                var (lab, ran) = Start((HoldB, Mine), (TwiceB, Other));
                lab.Hold(new PadState { Buttons = PadButtons.B }, 0.05);
                if (letGo) lab.Idle(0.05);
                if (isGone) lab.Hold(null, 0.1);
                else lab.Lab.IsAppInFront = true;
                lab.Hold(new PadState { Buttons = letGo ? 0 : PadButtons.B }, 1);
                lab.Idle(1);
                Assert.Empty(ran);
                Assert.Empty(lab.Log);
            }
        }
    }

    [Fact]
    public void AButtonHeldWhileItGetsAGestureIsNotOne()
    {
        var (lab, ran) = Start(ControlMap.Default);
        lab.Hold(new PadState { RightTrigger = 1 }, 0.1);
        lab.Lab.Settings = LabSettings.Default with { Controls = ControlMap.Default.WithGesture(new PadGesture(GestureKind.Hold, PadControl.RightTrigger), Mine) };
        lab.Hold(new PadState { RightTrigger = 1 }, 1);
        lab.Idle(0.1);
        Assert.Empty(ran);
        Assert.Equal(["Primary down", "Primary up"], lab.Log);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RandomPressesNeverLeaveAnythingHeld(bool hasGestures)
    {
        var map = !hasGestures ? ControlMap.Default : ControlMap.Default.WithGesture(HoldB, Mine).WithGesture(TwiceB, Mine).WithGesture(BWithX, Mine)
            .WithGesture(new PadGesture(GestureKind.DoubleTap, PadControl.RightTrigger), Mine).WithGesture(PadGesture.Together(PadControl.A, PadControl.RightTrigger), Mine);
        var (lab, _) = Start(map);
        var random = new Random(7);
        PadButtons[] buttons = [PadButtons.A, PadButtons.B, PadButtons.X, PadButtons.LeftBumper];
        for (var i = 0; i < 3000; i++)
        {
            var held = buttons.Where(_ => random.Next(3) == 0).Aggregate(PadButtons.None, (a, b) => a | b);
            lab.Hold(new PadState { Buttons = held, RightTrigger = random.Next(2), LeftStick = new Vector2(random.Next(2) * 0.4f, 0) }, random.Next(1, 200) / 1000.0);
        }

        lab.Idle(1);
        Assert.Contains("Primary down", lab.Log);
        foreach (var button in new[] { "Primary", "Secondary", "Back" }) Assert.Equal(lab.Log.Count(l => l == button + " down"), lab.Log.Count(l => l == button + " up"));
    }

    [Fact]
    public void TheWindowButtonOnlyHasADoubleTapAndGesturesMoveWithASwap()
    {
        Assert.False(ControlMap.Default.Allows(PadControl.LeftBumper, GestureKind.Hold));
        Assert.True(ControlMap.Default.Allows(PadControl.LeftBumper, GestureKind.DoubleTap));
        Assert.True(ControlMap.Default.Allows(PadControl.View, GestureKind.Hold));
        Assert.Throws<ArgumentException>(() => ControlMap.Default.WithGesture(new PadGesture(GestureKind.Hold, PadControl.LeftBumper), Mine));
        var hold = new PadGesture(GestureKind.Hold, PadControl.RightBumper);
        var swapped = ControlMap.Default.WithGesture(hold, Mine).WithGesture(BWithX, Other).Assign(PadControl.LeftBumper, PadControl.RightBumper).Assign(PadControl.A, PadControl.B);
        Assert.Equal(Mine, swapped.ActionOf(hold with { Control = PadControl.LeftBumper }));
        Assert.Equal(Other, swapped.ActionOf(PadGesture.Together(PadControl.A, PadControl.X)));
    }

    [Fact]
    public void TheyAreSavedAndSharedAndBadOnesAreRefused()
    {
        var map = ControlMap.Default.WithGesture(HoldB, Mine).WithGesture(TwiceB, "padshift:copy").WithGesture(PadGesture.Together(PadControls.Extra(9), PadControl.A), Other);
        var profile = new LabConfiguration("x", Abilities.Jumps, LabSettings.Default with { Controls = map });
        Assert.Equal(map, ConfigurationFormat.Read(ConfigurationFormat.Write(profile)).Settings.Controls);
        Assert.Equal(map, ShareCode.Read(ShareCode.Write(profile)).Settings.Controls);
        Assert.DoesNotContain("gestures", ConfigurationFormat.Write(profile with { Settings = LabSettings.Default }));

        foreach (var bad in new[] { "hold:left_bumper", "hold:left_stick", "hold:a+b", "together:a", "together:b+a", "together:a+a", "together:a+b+x", "hold:", "triple:a", "hold:a:b", "together:a+nope" })
        {
            Assert.Throws<ConfigurationFormatException>(() => ConfigurationFormat.Read("""{"version":7,"model":"hybrid","gestures":{"GESTURE":"user:action/00ff"}}""".Replace("GESTURE", bad)));
        }

        Assert.Throws<ConfigurationFormatException>(() => ConfigurationFormat.Read("""{"version":7,"model":"hybrid","gestures":{"hold:a":"cmd /c x"}}"""));
        var many = string.Join(",", Enumerable.Range(1, ControlMap.MostGestures + 1).Select(i => $"\"hold:extra_{i}\":\"{Mine}\""));
        Assert.Throws<ConfigurationFormatException>(() => ConfigurationFormat.Read("""{"version":7,"model":"hybrid","gestures":{GESTURES}}""".Replace("GESTURES", many)));
    }
}
