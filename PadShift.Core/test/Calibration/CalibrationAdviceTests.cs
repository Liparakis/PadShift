using PadShift.Core.Calibration;
using PadShift.Core.Settings;

namespace PadShift.Core.Tests.Calibration;

public class CalibrationAdviceTests {
    private static readonly LabSettings Before = LabSettings.Default;

    private static AimTry[] Tries(double seconds, int overshoots) {
        return [.. Enumerable.Repeat(new AimTry(400, 40, seconds, overshoots), 8)];
    }

    [Fact]
    public void ADriftingStickGetsALargerDeadzoneAndASteadyOneASmaller() {
        var after = CalibrationAdvice.Sticks(Before, new StickRange(0.2, 0.9), new StickRange(0.02, 1));
        Assert.Equal((0.24, 0.87), (after.LeftInnerDeadzone, after.LeftOuterDeadzone));
        Assert.Equal((0.06, 0.97), (after.RightInnerDeadzone, after.RightOuterDeadzone));
    }

    [Fact]
    public void ABrokenOrUnpushedStickGivesUsableValues() {
        var after = CalibrationAdvice.Sticks(Before, new StickRange(0.9, 0.1), new StickRange(0, 0));
        Assert.Equal((0.35, Before.LeftOuterDeadzone), (after.LeftInnerDeadzone, after.LeftOuterDeadzone));
        Assert.True(after.RightInnerDeadzone < after.RightOuterDeadzone);
    }

    [Fact]
    public void ALightPullClicksSoonerAndAlwaysReleasesBelowThePress() {
        var after = CalibrationAdvice.Trigger(Before, [0.5, 0.55, 1]);
        Assert.True(after.ClickPressPoint < Before.ClickPressPoint);
        Assert.All(
            [0.05, 0.2, 1], peak => {
                var one = CalibrationAdvice.Trigger(Before, [peak]);
                Assert.True(one.ClickReleasePoint < one.ClickPressPoint);
            }
        );
    }

    private static AimTry[] Mixed(int largeMisses, int smallMisses, double seconds = 0.9) {
        return [
            .. Tries(seconds, largeMisses).Take(6), .. Enumerable.Repeat(new AimTry(400, 18, seconds, smallMisses), 6)
        ];
    }

    [Fact]
    public void MissingOnlySmallTargetsImprovesPrecisionAndKeepsTheSpeed() {
        var rounds = new PointerRounds(Before, Abilities.Magnet);
        Assert.True(rounds.Add(Mixed(0, 2)));
        var after = rounds.Settings;
        Assert.Equal(Before.PointerSpeed, after.PointerSpeed);
        Assert.True(
            after.PointerCurve > Before.PointerCurve && after.MagnetPull > Before.MagnetPull &&
            after.MagnetSlowdown < Before.MagnetSlowdown
        );
    }

    [Fact]
    public void MissingOnlyLargeTargetsChangesOnlyTheSpeed() {
        var rounds = new PointerRounds(Before, Abilities.Magnet);
        Assert.True(rounds.Add(Mixed(2, 0)));
        Assert.True(rounds.Settings.PointerSpeed < Before.PointerSpeed);
        Assert.Equal(Before, rounds.Settings with { PointerSpeed = Before.PointerSpeed });
        Assert.True(CalibrationAdvice.Reach(Before, Tries(3, 0)).PointerSpeed > Before.PointerSpeed);
    }

    [Fact]
    public void EachPartIsKeptOrTakenBackOnItsOwn() {
        var rounds = new PointerRounds(Before, Abilities.Jumps);
        Assert.True(rounds.Add(Mixed(1, 1)));
        Assert.True(rounds.Abilities.HasFlag(Abilities.Slowdown));
        var tried = rounds.Settings;
        Assert.False(rounds.Add(Mixed(0, 3)));
        Assert.Equal(Before with { PointerSpeed = tried.PointerSpeed }, rounds.Settings);
        Assert.Equal(Abilities.Jumps, rounds.Abilities);
        Assert.Equal(((1, 0), (1, 1)), (rounds.LargeMisses, rounds.SmallMisses));
    }

    [Fact]
    public void ItStopsWhenAllIsWellAndNeverTakesMoreThanThreeRounds() {
        Assert.False(new PointerRounds(Before, Abilities.None).Add(Mixed(0, 0)));
        var rounds = new PointerRounds(Before, Abilities.Magnet);
        Assert.True(rounds.Add(Mixed(3, 3)));
        Assert.True(rounds.Add(Mixed(2, 2)));
        Assert.False(rounds.Add(Mixed(1, 1)));
    }

    [Fact]
    public void FiddlingOnSmallTargetsCountsAsImprecise() {
        Assert.True(CalibrationAdvice.IsImprecise(Enumerable.Repeat(new AimTry(300, 18, 2, 0, 1), 6)));
        Assert.False(CalibrationAdvice.IsImprecise(Enumerable.Repeat(new AimTry(300, 18, 2, 0, 0.2), 6)));
    }

    [Fact]
    public void OnlyWhatWasMeasuredChangesAndEverythingStaysInRange() {
        var own = Before with { PointerSmoothingMs = 23, PointerSpeed = 200, MagnetPull = 1.5 };
        for (var i = 0; i < 10; i++)
            own = CalibrationAdvice.Precision(CalibrationAdvice.Reach(own, Mixed(5, 5)), Mixed(5, 5));
        Assert.Equal(23, own.PointerSmoothingMs);
        Assert.All(ParameterCatalog.All, p => Assert.InRange(p.Get(own), p.Minimum, p.Maximum));
    }

    [Fact]
    public void TheEasierRoundHasLessEffort() {
        Assert.True(CalibrationAdvice.Effort(Tries(1, 0)) < CalibrationAdvice.Effort(Tries(1, 1)));
        Assert.True(CalibrationAdvice.Effort(Tries(1, 0)) < CalibrationAdvice.Effort(Tries(2, 0)));
    }
}
