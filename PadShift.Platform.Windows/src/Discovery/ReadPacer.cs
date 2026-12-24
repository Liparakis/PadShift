using System.Diagnostics;
using System.Runtime.InteropServices;
using PadShift.Core.Diagnostics;
using PadShift.Core.Discovery;
using PadShift.Core.Settings;
using PadShift.Platform.Windows.Native;

namespace PadShift.Platform.Windows.Discovery;

/// <summary>Ends a pass early. The window keeps its marks or level, so the caller knows what to do next.</summary>
internal sealed class ReadStoppedException(string reason, bool isTooSlow = false) : Exception(reason)
{
    /// <summary>True when the app answered too slowly. Its discovery level may be lower now.</summary>
    public bool IsTooSlow { get; } = isTooSlow;
}

/// <summary>
/// Every call into another app goes through here. It times the call, spends the budget, waits when
/// the budget is used up, and ends the pass when a call was too slow.
/// </summary>
/// <remarks>
/// A budget cannot stop a call already sent. What it can do is keep each request small, notice a
/// slow answer, and make sure the next request is smaller or never sent. Worker thread only.
/// </remarks>
internal sealed class ReadPacer(CostLedger ledger, LabTimings timings, Func<LabSettings> settings, Func<bool> stillWanted)
{
    private const int TimeoutError = unchecked((int)0x80131505);
    private readonly WorkBudget _budget = new();
    private string _app = "";
    private string _page = "";
    private bool _tooSlow;
    private bool _firstContact;

    public double BusyMs { get; private set; }
    public long Calls { get; private set; }

    public void Begin(string app, string page, bool firstContact)
    {
        _firstContact = firstContact;
        _app = app;
        _page = page;
        BusyMs = 0;
        _tooSlow = false;
    }

    public T Call<T>(Func<T> call)
    {
        WaitForBudget();
        var started = Stopwatch.GetTimestamp();
        var timedOut = false;
        try
        {
            return call();
        }
        catch (COMException e) when (e.HResult == TimeoutError)
        {
            timedOut = true;
            throw new ReadStoppedException("The app did not answer in time", isTooSlow: true);
        }
        finally
        {
            var spent = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            Calls++;
            BusyMs += spent;
            _budget.Spend(spent);
            timings.DiscoveryCall.Add(spent);
            if (ledger.RecordCall(_app, _page, spent, settings().DiscoveryCallBudgetMs, timedOut, _firstContact) && !timedOut) _tooSlow = true;
        }
    }

    private void WaitForBudget()
    {
        if (_tooSlow)
        {
            _tooSlow = false;
            throw new ReadStoppedException("Reading this app is slow", isTooSlow: true);
        }

        while (true)
        {
            if (!stillWanted()) throw new ReadStoppedException("No longer needed");
            var current = settings();
            var delay = _budget.Delay(MonotonicClock.Now, current.DiscoveryDutyPercent, current.DiscoveryBurstMs);
            if (delay <= 0) return;
            Thread.Sleep((int)Math.Clamp(delay, 1, 50));
        }
    }
}
