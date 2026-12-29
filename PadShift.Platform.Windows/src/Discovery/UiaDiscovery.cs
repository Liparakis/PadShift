using System.Numerics;
using System.Runtime.InteropServices;
using Interop.UIAutomationClient;
using PadShift.Core.Diagnostics;
using PadShift.Core.Discovery;
using PadShift.Core.Geometry;
using PadShift.Core.Scene;
using PadShift.Core.Settings;
using PadShift.Platform.Windows.Native;

namespace PadShift.Platform.Windows.Discovery;

/// <summary>Counters for the lab's panel. No content.</summary>
public sealed record DiscoveryActivity(
    long Calls,
    long Reads,
    long Events,
    string App,
    DiscoveryLevel Level,
    string Note
);

/// <summary>
///     Keeps the scene current through UI Automation.
/// </summary>
/// <remarks>
///     <para>
///         Discovery may get worse. The apps being read may not get slower. So nothing is read unless
///         the user is navigating by target, only changed parts are read again, every request is small, and
///         an app that answers slowly gets a lower <see cref="DiscoveryLevel" />, which is remembered.
///     </para>
///     <para>
///         One worker thread owns all windows. Other threads only set the demand, mark changes, and
///         read the published snapshot. Click checks run on <see cref="TargetVerifier" />'s thread.
///     </para>
/// </remarks>
public sealed class UiaDiscovery : IDiscovery, IDisposable {
    private const double MaximumQuietWait = 0.3;
    private const double CatalogInterval = 0.05;
    private const double FloodedRefresh = 1;
    private const double FirstFailureWait = 0.25;
    private const double BusyWait = 0.25;
    private const int FailuresBeforeGivingUp = 3;
    private const double FollowUpWait = 0.1, LateFollowUpWait = 0.25;
    private const int MaximumFollowUps = 10;
    private const int FollowUpsBeforeUse = 4;
    private const double BlankShare = 0.25;
    private const double LargestFollowUpMs = 60;

    private const float NearRefreshDistance = 120;

    // How long the active window must keep its place and size before any app is read again.
    private const double SettleTime = 0.15;

    // A moving window is followed this often, so the highlight does not trail behind it.
    private const double MovingInterval = 0.016;

    private const double MovingTime = 0.3;

    // While an app is changing, the targets around the pointer are located again this often.
    private const double FollowInterval = 0.04;
    private const int MostFollowed = 6;
    private const double StillTime = 0.15;

    private const double LongestFollowing = 1.2;

    // With more new elements than this, one read of the window costs less than finding each one's place.
    private const int MostUnknown = 8;
    private const float FollowRadius = 200;
    private readonly WindowCatalog _catalog = new();
    private readonly Lock _demandGate = new();

    private readonly CostLedger _ledger;
    private readonly Func<LabSettings> _settings;
    private readonly Thread _thread;
    private readonly LabTimings _timings;
    private readonly TargetVerifier _verifier = new();
    private readonly AutoResetEvent _wake = new(false);
    private readonly Dictionary<nint, TrackedWindow> _windows = [];
    private volatile DiscoveryActivity _activity = new(0, 0, 0, "", DiscoveryLevel.Full, "Idle");
    private long _changedWindow;
    private volatile SceneSnapshot _current = SceneSnapshot.Empty;
    private DiscoveryDemand _demand;
    private long _generation;
    private volatile Dictionary<long, IReadOnlyDictionary<string, TargetHandle>> _handles = [];
    private double _movedAt = double.NegativeInfinity;
    private List<CatalogWindow> _order = [];
    private long _pastEvents;
    private CatalogWindow? _reading;
    private long _reads;
    private double _settledAt;
    private volatile bool _stopping;

    public UiaDiscovery(CostLedger ledger, LabTimings timings, Func<LabSettings> settings) {
        _ledger = ledger;
        _timings = timings;
        _settings = settings;
        _thread = new Thread(Run)
            { IsBackground = true, Name = "PadShift discovery", Priority = ThreadPriority.BelowNormal };
        _thread.SetApartmentState(ApartmentState.MTA);
        _thread.Start();
    }

    public DiscoveryActivity Activity => _activity;

    private DiscoveryDemand Demand {
        get {
            lock (_demandGate) {
                return _demand;
            }
        }
    }

    private bool IsWanted => !_stopping && Demand.Wanted;

    // Positions read before and after a move do not fit together, and an app that is being resized
    // is busy enough. So a move ends the pass.
    private bool HasReadWindowMoved => _reading is { } window && Win32.FrameBounds(window.Handle) != window.Bounds;

    public SceneSnapshot Current => _current;

    public void SetDemand(DiscoveryDemand demand) {
        bool started;
        lock (_demandGate) {
            started = demand.Wanted && !_demand.Wanted;
            _demand = demand;
        }

        if (started) _wake.Set();
    }

    public void ReportChange(long windowId) {
        Interlocked.Exchange(ref _changedWindow, windowId);
        _wake.Set();
    }

    public void BeginCheck(Target target) {
        _verifier.Begin(target, _handles.GetValueOrDefault(target.WindowId)?.GetValueOrDefault(target.Id));
    }

    public CheckResult PollCheck() {
        return _verifier.Poll();
    }

    public void Dispose() {
        _stopping = true;
        _wake.Set();
        _thread.Join(1000);
        _verifier.Dispose();
    }

    /// <summary>Raised on the worker thread after a new scene is available.</summary>
    public event Action? SceneChanged;

    private void Run() {
        var (automation, request) = UiaClient.Create();
        var pacer = new ReadPacer(_ledger, _timings, _settings, () => IsWanted && !HasReadWindowMoved);
        var reader = new WindowReader(automation, request, pacer);
        while (!_stopping) {
            if (!Demand.Wanted) {
                Rest(automation);
                _wake.WaitOne();
                continue;
            }

            var now = MonotonicClock.Now;
            RefreshCatalog(automation, now);
            var wait = now - _movedAt < MovingTime ? MovingInterval : CatalogInterval;
            foreach (var window in now < _settledAt ? [] : WindowsToRead()) {
                if (ReadIfDue(automation, reader, pacer, window) is { } due) wait = Math.Min(wait, due);
            }

            _wake.WaitOne((int) Math.Ceiling(Math.Max(0.005, wait) * 1000));
        }

        Rest(automation);
    }

    /// <summary>Stops listening to every app. What was read is kept and marked as possibly outdated.</summary>
    private void Rest(IUIAutomation automation) {
        var now = MonotonicClock.Now;
        foreach (var window in _windows.Values) {
            Unsubscribe(automation, window);
            window.Rate.Reset();
            window.Dirty.MarkAll(now);
        }

        // Windows may move or change size while nobody looks. Marked as unread, a jump waits until the
        // window list is checked again, which takes a few milliseconds when nothing changed.
        _order = [];
        var scene = _current;
        _current = scene with { Windows = [.. scene.Windows.Select(w => w with { IsRead = false })] };
        _activity = _activity with { Note = "Idle" };
    }

    private void RefreshCatalog(IUIAutomation automation, double now) {
        var changed = Interlocked.Exchange(ref _changedWindow, 0);
        var order = _catalog.Read();
        var publish = !order.Select(Shape).SequenceEqual(_order.Select(Shape));
        _order = order;
        foreach (var info in order) {
            if (!_windows.TryGetValue(info.Handle, out var window)) {
                _windows[info.Handle] = window = new TrackedWindow(info);
                window.Dirty.MarkAll(now);
            } else if (window.Info.Bounds != info.Bounds) {
                _movedAt = now;
                if (info.IsActive) _settledAt = now + SettleTime;
                var sameSize = window.Info.Bounds.Width == info.Bounds.Width &&
                               window.Info.Bounds.Height == info.Bounds.Height;
                if (!sameSize) window.Forget();
                if (!sameSize || window.MoveTo(info)) window.Dirty.MarkAll(now);
                publish = true;
            }

            // Usually a new page. The old targets stay as suspect until it is read, since some apps
            // change their title all the time.
            if (window.Info.Page != info.Page) {
                window.FollowUps = 0;
                window.Dirty.MarkAll(now);
                publish = true;
            }

            var uncovered = !window.Info.Visible.SequenceEqual(info.Visible);
            window.Info = info;
            if (uncovered) {
                // Browsers drop hidden content, so a window that comes into view is read again.
                window.RebuildTargets();
                window.Dirty.MarkAll(now);
                publish = true;
            }

            if (info.Handle == changed) {
                window.Dirty.MarkAll(now);
                publish = true;
            }
        }

        foreach (var gone in _windows.Keys.Except(order.Select(w => w.Handle)).ToList()) {
            Unsubscribe(automation, _windows[gone]);
            _pastEvents += _windows[gone].Rate.Total;
            _windows.Remove(gone);
        }

        if (publish) Publish();

        static (nint, PixelRect, bool) Shape(CatalogWindow w) {
            return (w.Handle, w.Bounds, w.IsActive);
        }
    }

    // Only the window being used is read: the one under the pointer with its menus and dialogs, then
    // the active one. Others are read when the user moves into them.
    private List<TrackedWindow> WindowsToRead() {
        var pointer = Demand.Pointer;
        var under = _order.FirstOrDefault(w => w.Bounds.Contains(pointer));
        return _order.Where(w => under is not null && w.Group == under.Group)
                     .Concat(_order.Where(w => w.IsActive && w.Group != under?.Group))
                     .Select(w => _windows[w.Handle]).ToList();
    }

    /// <summary>Reads the window if it is time. Returns seconds until it will be, or null.</summary>
    private double? ReadIfDue(IUIAutomation automation, WindowReader reader, ReadPacer pacer, TrackedWindow window) {
        var now = MonotonicClock.Now;
        if (now < window.RetryAt) return window.RetryAt - now;
        var level = _ledger.Level(window.Info.App, window.Info.Page);
        var pointer = Demand.Pointer;
        if (level != window.Level) window.Dirty.MarkAll(now);
        if (level is DiscoveryLevel.Near or DiscoveryLevel.Points &&
            (pointer - window.ReadAround).Length() > NearRefreshDistance) window.Dirty.MarkAll(now);
        if (window.Rate.IsFlooded) {
            Unsubscribe(automation, window);
            if (now - window.LastRead > FloodedRefresh) window.Dirty.MarkAll(now);
        }

        var quiet = window.IsRead ? _settings().DiscoveryQuietMs / 1000 : 0;
        if (window.Dirty.DueIn(now, quiet, MaximumQuietWait) is not { } due) {
            // Scrolling goes on for a moment without an event for every step.
            return now - window.LastMoved < MovingTime ? Follow(pacer, reader, window, pointer) : null;
        }

        // A read takes longer than things stay in place while they move, so knowing where they are goes first.
        var isMoving = now - window.LastMoved < StillTime && now - window.LastRead < LongestFollowing;
        if (due > 0 || isMoving)
            return Math.Min(due > 0 ? due : FollowInterval, Follow(pacer, reader, window, pointer));
        Read(automation, reader, pacer, window, level, (int) pointer.X, (int) pointer.Y);
        return 0;
    }

    /// <summary>
    ///     Locates the targets around the pointer again, so the highlight stays on them until the app is read. Returns
    ///     seconds until the next time.
    /// </summary>
    private double Follow(ReadPacer pacer, WindowReader reader, TrackedWindow window, Vector2 pointer) {
        var wait = window.LastFollowed + FollowInterval - MonotonicClock.Now;
        if (!window.IsRead || window.Root is not { } root || window.Level != DiscoveryLevel.Full) return FollowInterval;
        if (wait > 0) return wait;
        window.LastFollowed = MonotonicClock.Now;
        pacer.Begin(window.Info.App, window.Info.Page, false);
        var moved = false;
        try {
            var near = window.Targets.Select(t => (t.Id, Distance: Vector2.Distance(t.Visible.Clamp(pointer), pointer)))
                             .Where(t => t.Distance <= FollowRadius).OrderBy(t => t.Distance).Take(MostFollowed);
            foreach (var (id, _) in near) {
                if (root.Find(id) is not { } node || reader.Locate(node) is not { } place ||
                    place == node.Bounds) continue;
                node.Bounds = place;
                moved = true;
            }
        } catch (Exception e) when (e is COMException or ReadStoppedException) {
            // The window is marked as changed, so the coming read finds out what happened.
        }

        if (moved) {
            window.LastMoved = MonotonicClock.Now;
            window.RebuildTargets();
            Publish();
        }

        return FollowInterval;
    }

    private void Read(
        IUIAutomation automation,
        WindowReader reader,
        ReadPacer pacer,
        TrackedWindow window,
        DiscoveryLevel level,
        int x,
        int y
    ) {
        var info = window.Info;
        var marks = window.Dirty.Take();
        window.Level = level;
        window.LastRead = MonotonicClock.Now;
        window.ReadAround = new Vector2(x, y);
        var note = "";
        _reading = info;
        pacer.Begin(info.App, info.Page, !window.IsRead);
        try {
            if (level == DiscoveryLevel.Off) {
                window.Root = null;
                Unsubscribe(automation, window);
            } else {
                ReadParts(automation, reader, pacer, window, marks, level, x, y);
                _ledger.RecordPass(info.App, info.Page, pacer.BusyMs);
                _timings.DiscoveryPass.Add((MonotonicClock.Now - window.LastRead) * 1000);
                _reads++;
            }

            window.IsRead = true;
            window.Failures = 0;
            if (level == DiscoveryLevel.Full) LookForLateContent(window, pacer.BusyMs);
        } catch (ReadStoppedException stopped) {
            // A lowered level is applied by the next loop, which reads less. A busy app gets a moment to finish its own
            // work.
            note = stopped.Message;
            window.Dirty.MarkAll(MonotonicClock.Now);
            if (stopped.IsTooSlow) window.RetryAt = MonotonicClock.Now + BusyWait;
        } catch (Exception e) when (e is COMException or UnauthorizedAccessException or InvalidCastException
                                        or InvalidOperationException) {
            // Common while an app closes or rebuilds its interface. Windows running as administrator end up here too.
            note = $"Could not read: 0x{e.HResult:x8}";
            window.Dirty.MarkAll(MonotonicClock.Now);
            window.RetryAt = MonotonicClock.Now + FirstFailureWait * Math.Pow(2, Math.Min(window.Failures, 7));
            if (++window.Failures >= FailuresBeforeGivingUp) {
                window.Root = null;
                window.IsRead = true;
            }
        }

        window.RebuildTargets();
        _activity = new DiscoveryActivity(
            pacer.Calls, _reads, _pastEvents + _windows.Values.Sum(w => w.Rate.Total), info.App, level, note
        );
        Publish();
    }

    private static void LookForLateContent(TrackedWindow window, double busyMs) {
        var bounds = window.Info.Bounds;
        if (window.Root?.AwaitsPage(bounds, (long) (bounds.Area * BlankShare)) != true) {
            window.FollowUps = 0;
            return;
        }

        // A window that already has a lot of content is not a browser waiting for its page.
        // The window overview sometimes stays empty for longer and tells nobody when it is ready. It is soon closed again.
        var isLate = window.FollowUps >= MaximumFollowUps;
        if ((isLate && !window.Info.IsOfShell) || busyMs > LargestFollowUpMs) return;
        window.IsRead = window.FollowUps >= FollowUpsBeforeUse;
        if (!isLate) window.FollowUps++;
        var now = MonotonicClock.Now;
        window.RetryAt = now + (isLate ? LateFollowUpWait : FollowUpWait);

        // The finished page replaces the blank area, so reading only that area would find nothing.
        window.Dirty.MarkAll(now);
    }

    private static void ReadParts(
        IUIAutomation automation,
        WindowReader reader,
        ReadPacer pacer,
        TrackedWindow window,
        DirtyMarks marks,
        DiscoveryLevel level,
        int x,
        int y
    ) {
        var info = window.Info;
        if (level == DiscoveryLevel.Points) {
            window.Root = reader.ReadPoints(info.Content, info.Bounds, x, y);
            return;
        }

        if (level == DiscoveryLevel.Near) {
            window.Root = reader.ReadNear(info.Content, info.Bounds, window.Root, x, y);
            return;
        }

        if (!marks.Whole && window.Root is { } root && PartsToRead(reader, window, root, marks.Elements) is { } parts) {
            // A part inside one that was just read has been replaced.
            foreach (var part in parts.Where(p => root.Find(p.Id) == p)) reader.ReadAgain(part, info.Bounds);
            return;
        }

        // Listening first means that a change during the read is not missed.
        var target = automation.ElementFromHandle(info.Content);
        if (window.Listener is null && !window.Rate.IsFlooded) {
            window.ListenedRoot = target;
            window.Listener = pacer.Call(() => ChangeListener.Attach(automation, target, window.Dirty, window.Rate));
        }

        window.Root = reader.ReadAll(info.Content, info.Bounds, window.Root);
    }

    /// <summary>The known parts that cover all changes, or null when the whole window has to be read.</summary>
    private static List<UiaNode>? PartsToRead(
        WindowReader reader,
        TrackedWindow window,
        UiaNode root,
        IReadOnlyList<string> changed
    ) {
        var parts = new List<UiaNode>();
        var unknown = 0;
        foreach (var id in changed) {
            var sender = window.Listener?.TakeSender(id);
            if (root.Find(id) is { } known) {
                parts.Add(known);
                continue;
            }

            if (sender is null || ++unknown > MostUnknown) return null;
            if (reader.KnownPartAround(root, sender, out var isGone) is { } around) parts.Add(around);
            else if (!isGone) return null;
        }

        return [.. parts.Distinct()];
    }

    private void Unsubscribe(IUIAutomation automation, TrackedWindow window) {
        if (window.Listener is { } listener && window.ListenedRoot is { } root) listener.Detach(automation, root);
        window.Listener = null;
        window.ListenedRoot = null;
    }

    private void Publish() {
        var windows = _order.Select(w => _windows[w.Handle].ToScene());
        _handles = _order.ToDictionary(w => (long) w.Handle, w => _windows[w.Handle].Handles);
        _current = new SceneSnapshot(++_generation, MonotonicClock.Now, [.. windows]);
        SceneChanged?.Invoke();
    }
}
