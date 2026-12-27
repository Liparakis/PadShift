using Velopack;

namespace PadShift.Platform.Windows.Updates;

/// <summary>
///     Downloads new versions from GitHub in the background, if the user wants that. They are only put in place after
///     PadShift
///     has closed, so nothing changes while it is used. Without a channel it never goes online.
/// </summary>
/// <remarks>
///     Safe from any thread. One check runs at a time. <see cref="Changed" /> is raised on a pool thread. Velopack checks
///     the size and
///     hash of a download against the list of the release. An older version is never installed, so changing from betas to
///     finished
///     versions waits for the next finished one.
/// </remarks>
public sealed class AppUpdates : IDisposable {
    public const string Repository = "https://github.com/Liparakis/PadShift";

    private static readonly TimeSpan FirstCheck = TimeSpan.FromSeconds(20),
        Poll = TimeSpan.FromMinutes(10),
        Between = TimeSpan.FromHours(6);

    private readonly Lock _gate = new();

    private readonly UpdateManager _installed;
    private readonly Func<bool> _isBusy;

    private readonly Func<bool, UpdateManager> _managerOf;
    private readonly TimeProvider _time;
    private readonly ITimer _timer;

    // All guarded by _gate.
    private UpdateChannel _channel;
    private bool _isChecking, _hasFailed, _restarts;
    private DateTimeOffset? _lastCheck;
    private int? _progress;
    private (UpdateManager Manager, VelopackAsset Version)? _ready;

    /// <param name="isBusy">True while a game is in front, which should not share its connection.</param>
    public AppUpdates(Func<bool> isBusy) : this(
        isBusy, includesBetas => new UpdateManager(new ReleaseSource(Repository, includesBetas)), TimeProvider.System
    ) {
    }

    internal AppUpdates(Func<bool> isBusy, Func<bool, UpdateManager> managerOf, TimeProvider time) {
        (_isBusy, _managerOf, _time) = (isBusy, managerOf, time);
        _installed = managerOf(false);
        _timer = time.CreateTimer(_ => _ = CheckIfDue(), null, FirstCheck, Poll);
    }

    public UpdateState State {
        get {
            lock (_gate) {
                return new UpdateState(
                    _channel, _installed.IsInstalled, _installed.CurrentVersion?.ToString(),
                    _ready?.Version.Version.ToString(), _hasFailed, _isChecking, _progress, _lastCheck
                );
            }
        }
    }

    public UpdateChannel Channel {
        get {
            lock (_gate) {
                return _channel;
            }
        }
        set {
            lock (_gate) {
                if (_channel == value) return;
                // What was downloaded for another channel may not be wanted on this one.
                (_channel, _ready, _lastCheck, _hasFailed, _restarts) = (value, null, null, false, false);
            }

            // Not at once, since passing over a choice also chooses it.
            _timer.Change(TimeSpan.FromSeconds(3), Poll);
        }
    }

    /// <summary>Starts the updater, which waits until this program has ended. Call it last.</summary>
    public void Dispose() {
        _timer.Dispose();
        lock (_gate) {
            if (_ready is not { } ready) return;
            ready.Manager.WaitExitThenApplyUpdates(ready.Version, true, _restarts);
            _ready = null;
        }
    }

    /// <summary><see cref="State" /> is different now.</summary>
    public event Action? Changed;

    /// <summary>The user wants the new version now, so PadShift should close. It opens again by itself. On any thread.</summary>
    public event Action? Restarting;

    /// <summary>Looks for a new version now, even while a game is in front.</summary>
    public void CheckNow() {
        _ = Check(true);
    }

    /// <summary>Closes PadShift to put the new version in place, and opens it again. Without one it looks for one first.</summary>
    public void Install() {
        bool isReady;
        lock (_gate) {
            (_restarts, isReady) = (true, _ready is not null);
        }

        if (isReady) Restarting?.Invoke();
        else CheckNow();
    }

    /// <summary>Looks for a new version and downloads it, unless that was done lately.</summary>
    internal Task CheckIfDue() {
        return Check(false);
    }

    internal async Task Check(bool isAsked) {
        UpdateChannel channel;
        lock (_gate) {
            // A check that already runs also answers this one.
            if (_channel == UpdateChannel.Off || _isChecking || !_installed.IsInstalled) return;
            if (!isAsked && (_isBusy() || _time.GetUtcNow() - _lastCheck < Between)) return;
            (_isChecking, channel) = (true, _channel);
        }

        Changed?.Invoke();
        (UpdateManager, VelopackAsset)? found = null;
        var failed = false;
        try {
            var manager = _managerOf(channel == UpdateChannel.Beta);
            if (await manager.CheckForUpdatesAsync().ConfigureAwait(false) is { } update) {
                await manager.DownloadUpdatesAsync(update, ShowProgress).ConfigureAwait(false);
                found = (manager, update.TargetFullRelease);
            }
        } catch (Exception) {
            // Whatever goes wrong here, PadShift itself works on. The user sees it in Settings.
            failed = true;
        }

        bool restarts;
        lock (_gate) {
            (_isChecking, _progress) = (false, null);
            if (_channel == channel) {
                // A failure is tried again at the next poll.
                (_lastCheck, _hasFailed, _ready) = (failed ? null : _time.GetUtcNow(), failed, found ?? _ready);
            }

            // Only for this check. Closing PadShift hours after the user asked for it would be a surprise.
            restarts = _restarts &= _ready is not null;
        }

        Changed?.Invoke();
        if (restarts) Restarting?.Invoke();
    }

    // In steps, since the window is drawn again for each one.
    private void ShowProgress(int percent) {
        lock (_gate) {
            if (_progress is { } shown && percent < shown + 10) return;
            _progress = percent;
        }

        Changed?.Invoke();
    }
}
