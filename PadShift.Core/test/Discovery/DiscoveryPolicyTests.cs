using PadShift.Core.Discovery;

namespace PadShift.Core.Tests.Discovery;

public class DiscoveryPolicyTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private readonly Clock _clock = new();

    private static void Strike(CostLedger ledger, string app, string page)
    {
        for (var i = 0; i < CostLedger.StrikesBeforeLowering; i++) Assert.True(ledger.RecordCall(app, page, 80, 8));
    }

    [Fact]
    public void OpeningFolderAfterFolderNeverLowersAnything()
    {
        var ledger = new CostLedger(_clock);
        for (var i = 0; i < 20; i++)
        {
            // The app is busy with its own work, so this read stops. The next one is fine.
            Assert.True(ledger.RecordCall("explorer", $"folder {i}", 84, 8));
            Assert.False(ledger.RecordPass("explorer", $"folder {i}", 200));
            Assert.Equal(DiscoveryLevel.Full, ledger.Level("explorer", $"folder {i}"));
            _clock.Now += TimeSpan.FromSeconds(1);
        }
    }

    [Fact]
    public void RareSlowAnswersOnOnePageAreForgotten()
    {
        var ledger = new CostLedger(_clock);
        for (var i = 0; i < 20; i++)
        {
            ledger.RecordCall("app", "page", 80, 8);
            _clock.Now += TimeSpan.FromSeconds(6);
        }

        Assert.Equal(DiscoveryLevel.Full, ledger.Level("app", "page"));
    }

    [Fact]
    public void ATimeoutLowersAtOnce()
    {
        var ledger = new CostLedger(_clock);
        ledger.RecordCall("app", "page", 300, 8, timedOut: true);
        Assert.Equal(DiscoveryLevel.Points, ledger.Level("app", "page"));
    }

    [Fact]
    public void RepeatedSevereCallsLowerThePageButNotTheApp()
    {
        var ledger = new CostLedger(_clock);
        Strike(ledger, "browser", "heavy");
        Assert.Equal(DiscoveryLevel.Near, ledger.Level("browser", "heavy"));
        Assert.Equal(DiscoveryLevel.Full, ledger.Level("browser", "light"));
    }

    [Fact]
    public void RepeatedCostStepsDownToOff()
    {
        var ledger = new CostLedger(_clock);
        for (var i = 0; i < 3; i++) Strike(ledger, "app", "page");
        Assert.Equal(DiscoveryLevel.Off, ledger.Level("app", "page"));
    }

    [Fact]
    public void ManySlightlySlowCallsAlsoLowerTheLevel()
    {
        var ledger = new CostLedger(_clock);
        for (var run = 0; run < CostLedger.StrikesBeforeLowering; run++)
        {
            Assert.Equal(DiscoveryLevel.Full, ledger.Level("app", "page"));
            for (var i = 0; i < CostLedger.SlowCallsBeforeDegrading - 1; i++) Assert.False(ledger.RecordCall("app", "page", 12, 8));
            Assert.True(ledger.RecordCall("app", "page", 12, 8));
        }

        Assert.Equal(DiscoveryLevel.Near, ledger.Level("app", "page"));
    }

    [Fact]
    public void AFewSlowCallsAmongManyAreAccepted()
    {
        var ledger = new CostLedger(_clock);
        for (var i = 0; i < 1000; i++) Assert.False(ledger.RecordCall("app", "page", i % 50 == 49 ? 15 : 0.3, 8));
    }

    [Fact]
    public void FirstContactForgivesASevereCallButNotAHopelessOne()
    {
        var ledger = new CostLedger(_clock);
        Assert.False(ledger.RecordCall("app", "page", 80, 8, firstContact: true));
        Assert.True(ledger.RecordCall("app", "page", 250, 8, firstContact: true));
    }

    [Fact]
    public void RetriesLaterAndWaitsLongerAfterFailingAgain()
    {
        var ledger = new CostLedger(_clock);
        Strike(ledger, "app", "page");
        _clock.Now += TimeSpan.FromMinutes(3);
        Assert.Equal(DiscoveryLevel.Full, ledger.Level("app", "page"));
        Strike(ledger, "app", "page");
        _clock.Now += TimeSpan.FromMinutes(3);
        Assert.Equal(DiscoveryLevel.Near, ledger.Level("app", "page"));
        _clock.Now += TimeSpan.FromMinutes(3);
        Assert.False(ledger.RecordPass("app", "page", 30));
        Assert.Equal(DiscoveryLevel.Full, ledger.Level("app", "page"));
    }

    [Fact]
    public void SeveralSlowPagesLowerTheAppAndThatSurvivesARestart()
    {
        var before = new CostLedger(_clock);
        foreach (var page in new[] { "a", "b", "c" }) Strike(before, "app", page);
        var after = new CostLedger(_clock);
        after.ImportApps(before.ExportApps());
        Assert.Equal(DiscoveryLevel.Near, after.Level("app", "new page"));
    }

    [Fact]
    public void BudgetAllowsABurstThenHoldsToTheShare()
    {
        var budget = new WorkBudget();
        Assert.Equal(0, budget.Delay(0, 10, 100));
        budget.Spend(120);
        Assert.Equal(200, budget.Delay(0, 10, 100), 3);
        Assert.Equal(0, budget.Delay(0.21, 10, 100));
    }

    [Fact]
    public void EventFloodCostsOneReadAndStaysBounded()
    {
        var dirty = new DirtyRegions(64);
        for (var i = 0; i < 10_000; i++) dirty.Mark("list", 0);
        Assert.Equal(1, dirty.Count);
        for (var i = 0; i < 10_000; i++) dirty.Mark($"item {i}", 0);
        Assert.Equal(1, dirty.Count);
        Assert.True(dirty.Take().Whole);
        Assert.Null(dirty.DueIn(1, 0.1, 0.3));
    }

    [Fact]
    public void ConstantChangesCannotPostponeAReadForever()
    {
        var dirty = new DirtyRegions();
        for (var t = 0.0; t < 0.3; t += 0.01) dirty.Mark("ticker", t);
        Assert.Equal(0, dirty.DueIn(0.31, 0.08, 0.3));
    }
}
