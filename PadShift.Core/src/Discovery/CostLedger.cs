namespace PadShift.Core.Discovery;

/// <summary>What is known about reading one app or page.</summary>
public sealed record CostRecord(DiscoveryLevel Level, double WorstCallMs, int Failures, DateTimeOffset RetryAt);

/// <summary>
///     Remembers what reading each app and page cost, and lowers the discovery level when it is too
///     much. Responsiveness of the app always wins over finding more targets.
/// </summary>
/// <remarks>
///     Pages are tracked for this session only and identified by an opaque key. Apps are saved between
///     sessions. One heavy page must not degrade a whole browser, so an app is only lowered after
///     <see cref="PagesBeforeAppDegrades" /> of its pages were. Every lowered level is retried later, one
///     step up, with a longer wait after each failure. Safe to use from any thread.
/// </remarks>
public sealed class CostLedger(TimeProvider time) {
    /// <summary>One call this slow is a visible stall in the app. See <see cref="StrikesBeforeLowering" />.</summary>
    public const double SevereCallMs = 50;

    public const double SeverePassMs = 1200;

    /// <summary>Lower limit for a call that no app can be expected to absorb, even once.</summary>
    public const double HopelessCallMs = 200;

    /// <summary>
    ///     Severe calls, or runs of slow ones, within <see cref="StrikeTime" /> that lower a page. A hopeless one counts
    ///     twice. One alone says little:
    ///     an app that is opening a folder or a page answers late because of its own work.
    /// </summary>
    public const int StrikesBeforeLowering = 3;

    public const int SlowCallsBeforeDegrading = 5;
    private const int SlowCallShare = 10;
    public const int PagesBeforeAppDegrades = 3;
    private const int MaximumEntries = 200;

    public static readonly TimeSpan StrikeTime = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan FirstRetry = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan LongestRetry = TimeSpan.FromDays(1);

    private readonly Dictionary<string, CostRecord> _apps = [];

    private readonly Dictionary<string, HashSet<string>> _degradedPages = [];
    private readonly Lock _gate = new();
    private readonly Dictionary<string, CostRecord> _pages = [];

    // Only of the last seconds, so it stays small.
    private readonly Dictionary<string, (int Count, DateTimeOffset Since)> _strikes = [];
    private int _calls;
    private int _slowCalls;

    public DiscoveryLevel Level(string app, string page) {
        lock (_gate) {
            return (DiscoveryLevel) Math.Max((int) LevelOf(_apps, app), (int) LevelOf(_pages, page));
        }
    }

    /// <summary>
    ///     Records one call into the app. Returns true when the app was too slow, which means the current pass should stop.
    ///     The level is lowered only when that keeps happening.
    /// </summary>
    /// <param name="firstContact">
    ///     True for the first read of a window. A browser prepares its page then,
    ///     which happens once and says little about later reads, so only a hopeless call counts.
    /// </param>
    public bool RecordCall(
        string app,
        string page,
        double milliseconds,
        double budgetMs,
        bool timedOut = false,
        bool firstContact = false
    ) {
        lock (_gate) {
            _calls++;
            if (milliseconds > budgetMs) _slowCalls++;
            var hopeless = timedOut || milliseconds >= HopelessCallMs;
            var severe = milliseconds >= SevereCallMs && !firstContact;

            // A few slow calls among hundreds are ordinary. One in ten is a slow app.
            var mostlySlow = _slowCalls >= SlowCallsBeforeDegrading && _slowCalls * SlowCallShare >= _calls &&
                             !firstContact;
            if (!hopeless && !severe && !mostlySlow) return false;
            if (timedOut || IsLastStrike(page, hopeless ? 2 : 1)) Lower(app, page, milliseconds, hopeless ? 2 : 1);
            _slowCalls = _calls = 0;
            return true;
        }
    }

    private bool IsLastStrike(string page, int weight) {
        var now = time.GetUtcNow();
        foreach (var old in _strikes.Where(s => now - s.Value.Since > StrikeTime).ToList()) _strikes.Remove(old.Key);
        var (count, since) = _strikes.GetValueOrDefault(page, (0, now));
        _strikes[page] = (count + weight, since);
        return count + weight >= StrikesBeforeLowering && _strikes.Remove(page);
    }

    /// <summary>
    ///     Records a finished pass by the time the app spent on it, not counting waits between calls.
    ///     Returns true when the level was lowered.
    /// </summary>
    public bool RecordPass(string app, string page, double busyMilliseconds) {
        lock (_gate) {
            _slowCalls = _calls = 0;
            if (busyMilliseconds >= SeverePassMs) {
                Lower(app, page, 0, 1);
                return true;
            }

            Confirm(_apps, app);
            Confirm(_pages, page);
            return false;
        }
    }

    public IReadOnlyDictionary<string, CostRecord> ExportApps() {
        lock (_gate) {
            return new SortedDictionary<string, CostRecord>(_apps, StringComparer.Ordinal);
        }
    }

    public void ImportApps(IEnumerable<KeyValuePair<string, CostRecord>> apps) {
        lock (_gate) {
            foreach (var (app, record) in apps.Take(MaximumEntries)) {
                if (Enum.IsDefined(record.Level) && record.Failures >= 0) _apps[app] = record;
            }
        }
    }

    /// <summary>Forgets everything, so every app is tried in full again.</summary>
    public void Clear() {
        lock (_gate) {
            _apps.Clear();
            _pages.Clear();
            _degradedPages.Clear();
            _strikes.Clear();
            _slowCalls = _calls = 0;
        }
    }

    private void Lower(string app, string page, double worstCall, int steps) {
        _slowCalls = _calls = 0;
        Degrade(_pages, page, worstCall, steps);
        if (!_degradedPages.TryGetValue(app, out var pages)) _degradedPages[app] = pages = [];
        pages.Add(page);
        if (pages.Count < PagesBeforeAppDegrades) return;
        Degrade(_apps, app, worstCall, 1);
        _degradedPages.Remove(app);
    }

    private void Degrade(Dictionary<string, CostRecord> records, string key, double worstCall, int steps) {
        var level = (DiscoveryLevel) Math.Min((int) DiscoveryLevel.Off, (int) LevelOf(records, key) + steps);
        var previous = records.GetValueOrDefault(key);
        var failures = (previous?.Failures ?? 0) + 1;
        var wait = TimeSpan.FromTicks(Math.Min(LongestRetry.Ticks, FirstRetry.Ticks << Math.Min(10, failures - 1)));
        if (previous is null && records.Count >= MaximumEntries) {
            records.Remove(records.MinBy(r => r.Value.RetryAt).Key);
        }

        records[key] = new CostRecord(
            level, Math.Max(worstCall, previous?.WorstCallMs ?? 0), failures, time.GetUtcNow() + wait
        );
    }

    // A successful pass during a retry makes the better level permanent.
    private void Confirm(Dictionary<string, CostRecord> records, string key) {
        if (!records.TryGetValue(key, out var record) || time.GetUtcNow() < record.RetryAt) return;
        var level = LevelOf(records, key);
        if (level == DiscoveryLevel.Full) records.Remove(key);
        else records[key] = record with { Level = level, RetryAt = time.GetUtcNow() + FirstRetry };
    }

    private DiscoveryLevel LevelOf(Dictionary<string, CostRecord> records, string key) {
        if (!records.TryGetValue(key, out var record)) return DiscoveryLevel.Full;
        var waiting = time.GetUtcNow() < record.RetryAt || record.Level == DiscoveryLevel.Full;
        return waiting ? record.Level : record.Level - 1;
    }
}
