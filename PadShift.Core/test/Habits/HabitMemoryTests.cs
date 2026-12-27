using System.Numerics;
using PadShift.Core.Calibration;
using PadShift.Core.Habits;
using PadShift.Core.Input;
using PadShift.Core.Settings;
using PadShift.Core.Tests.Fixtures;

namespace PadShift.Core.Tests.Habits;

public class HabitMemoryTests {
    [Fact]
    public void ClickedItemsHoldMoreAndPassedOnesLess() {
        var memory = new HabitMemory();
        Assert.Equal(1, memory.StrengthOf("new", "ListItem"));
        for (var i = 0; i < 5; i++) memory.Clicked("used");
        for (var i = 0; i < 20; i++) memory.Passed("used");
        for (var i = 0; i < 10; i++) memory.Passed("ignored");
        Assert.True(memory.StrengthOf("used", "ListItem") > 1);
        Assert.True(memory.StrengthOf("ignored", "ListItem") < 0.9);
    }

    [Fact]
    public void HabitsGrowGraduallyFromWhatMostPeopleClick() {
        var memory = new HabitMemory();
        Assert.True(memory.StrengthOf("x", "Button") > memory.StrengthOf("x", "Image"));
        var last = memory.StrengthOf("x", "ListItem");
        for (var i = 0; i < 8; i++) {
            memory.Clicked("x");
            var now = memory.StrengthOf("x", "ListItem");
            Assert.InRange(now - last, 0.001, 0.25);
            last = now;
        }
    }

    [Fact]
    public void ARepeatedOrderBecomesARoutine() {
        var memory = new HabitMemory();
        for (var i = 0; i < 12; i++) memory.Passed("send");
        var usual = memory.StrengthOf("send", "ListItem");
        memory.Clicked("send", "attach");
        Assert.True(memory.StrengthOf("send", "ListItem", "attach") <= memory.StrengthOf("send", "ListItem"));
        memory.Clicked("send", "attach");
        Assert.True(memory.StrengthOf("send", "ListItem", "attach") > memory.StrengthOf("send", "ListItem"));
        Assert.True(memory.StrengthOf("send", "ListItem", "other") > usual);
    }

    [Fact]
    public void TheCoachTakesSmallStepsAndTakesBackOneThatDidNotHelp() {
        var coach = new PointerCoach();

        bool Feed(double seconds, int overshoots) {
            return Enumerable.Range(0, PointerCoach.Batch).Aggregate(
                false, (c, _) => coach.Add(new AimTry(400, 40, seconds, overshoots)) || c
            );
        }

        Assert.True(Feed(1.2, 2));
        Assert.InRange(coach.Tuning.Speed, 0.95, 0.999);
        Assert.True(Feed(3, 2));
        Assert.Equal(Tuning.None, coach.Tuning);
        for (var i = 0; i < 200; i++) Feed(1.2, 2);
        Assert.InRange(coach.Tuning.Speed, 0.75, 0.8);
        Assert.Equal(1, coach.Tuning.Hold);
        Assert.False(coach.Add(new AimTry(400, 40, 60, 0)));
        for (var i = 0; i < PointerCoach.Batch; i++) coach.Add(new AimTry(400, 18, 1.2, 2));
        Assert.True(coach.Tuning.Hold > 1);
    }

    [Fact]
    public void ANewHabitReplacesAnOldOne() {
        var memory = new HabitMemory();
        for (var i = 0; i < 500; i++) memory.Passed("item");
        for (var i = 0; i < 15; i++) memory.Clicked("item");
        Assert.True(memory.StrengthOf("item", "ListItem") > 1);
    }

    [Fact]
    public void ItNeverGrowsWithoutLimitAndKeepsWhatIsUsed() {
        var memory = new HabitMemory();
        memory.Clicked("favorite");
        for (var i = 0; i < 3 * HabitMemory.Most; i++) memory.Passed($"item {i}");
        Assert.InRange(memory.Count, 1, HabitMemory.Most);
        Assert.True(memory.StrengthOf("favorite", "ListItem") > 1);
    }

    [Fact]
    public void NamesAreNotKeptAndForgettingChangesEveryKey() {
        var memory = new HabitMemory();
        var item = SessionHarness.MakeTarget("a", 0, 0) with { Name = "Message from Ann" };
        var key = memory.KeyOf("chat", item)!;
        Assert.DoesNotContain("Ann", key, StringComparison.OrdinalIgnoreCase);
        Assert.NotEqual(key, memory.KeyOf("other", item));
        Assert.Null(memory.KeyOf("chat", item with { Name = " " }));
        memory.Clicked(key);
        memory.Forget();
        Assert.Equal(0, memory.Count);
        Assert.NotEqual(key, memory.KeyOf("chat", item));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheSessionLearnsOnlyWhenItIsOn(bool isOn) {
        var lab = new SessionHarness(Abilities.Magnet);
        lab.Lab.Habits.IsOn = isOn;
        var item = SessionHarness.MakeTarget("a", 480, 490);
        lab.Discovery.Current = SessionHarness.MakeScene(item);
        lab.Hold(new PadState { LeftStick = new Vector2(0.2f, 0) }, 0.05);
        lab.Hold(new PadState { RightTrigger = 1 }, 0.1);
        lab.Idle(0.1);
        Assert.Contains("Primary down", lab.Log);
        Assert.Equal(isOn ? 1 : 0, lab.Lab.Habits.Export().Habits.Values.Sum(h => h.Clicked));
    }

    [Fact]
    public void PassingAnItemWithTheStickIsNoticed() {
        var lab = new SessionHarness(Abilities.Magnet);
        lab.Lab.Habits.IsOn = true;
        lab.Discovery.Current = SessionHarness.MakeScene(SessionHarness.MakeTarget("a", 560, 490));
        lab.Hold(new PadState { LeftStick = Vector2.UnitX }, 0.5);
        Assert.Equal(1, Assert.Single(lab.Lab.Habits.Export().Habits.Values).Passed);
    }
}
