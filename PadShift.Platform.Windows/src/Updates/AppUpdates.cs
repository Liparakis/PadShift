using Velopack;

namespace PadShift.Platform.Windows.Updates;

/// <summary>
/// Downloads new versions from GitHub in the background, if the user wants that. They are only put in place after PadShift
/// has closed, so nothing changes while it is used. Without a channel it never goes online.
/// </summary>
/// <remarks>
/// Safe from any thread. One check runs at a time. <see cref="Changed"/> is raised on a pool thread. Velopack checks the size and
/// hash of a download against the list of the release. An older version is never installed, so changing from betas to finished
/// versions waits for the next finished one.
/// </remarks>
public sealed class AppUpdates : IDisposable
{
    public const string Repository = "https://github.com/Liparakis/PadShift";
    private static readonly TimeSpan FirstCheck = TimeSpan.FromSeconds(20), Poll = TimeSpan.FromMinutes(10), Between = TimeSpan.FromHours(6);
    private readonly Func<bool, UpdateManager> _managerOf;
    private readonly Func<bool> _isBusy;
    private readonly TimeProvider _time;
    private readonly ITimer _timer;
    private readonly Lock _gate = new();
    private readonly UpdateManager _installed;
    // All guarded by _gate.
    private UpdateChannel _channel;
    private (UpdateManager Manager, VelopackAsset Version)? _ready;
    private DateTimeOffset? _lastCheck;
    private bool _isChecking, _hasFailed, _restarts;

    /// <param name="isBusy">True while a game is in front, which should not share its connection.</param>
    public AppUpdates(Func<bool> isBusy) : this(isBusy, includesBetas => new UpdateManager(new ReleaseSource(Repository, includesBetas)), TimeProvider.System) { }

    internal AppUpdates(Func<bool> isBusy, Func<bool, UpdateManager> managerOf, TimeProvider time)
    {
        (_isBusy, _managerOf, _time) = (isBusy, managerOf, time);
        _installed = managerOf(false);
        _timer = time.CreateTimer(_ => _ = CheckIfDue(), null, FirstCheck, Poll);
    }

    /// <summary>A new version is ready, or the last check ended differently than the one before.</summary>
    public event Action? Changed;

    /// <summary>The user wants the new version now, so PadShift should close. It opens again by itself.</summary>
    public event Action? Restarting;

    /// <summary>False for a copy that was built or unpacked instead of installed.</summary>
    public bool CanUpdate => _installed.IsInstalled;

    /// <summary>The version that runs, or null for a copy that was not installed.</summary>
    public string? Version => _installed.CurrentVersion?.ToString();

    /// <summary>The downloaded version that waits for PadShift to close, or null.</summary>
    public string? Ready { get { lock (_gate) return _ready?.Version.Version.ToString(); } }

    /// <summary>Whether the last check did not work, such as without a connection. It is tried again.</summary>
    public bool HasFailed { get { lock (_gate) return _hasFailed; } }

    public UpdateChannel Channel
    {
        get { lock (_gate) return _channel; }
        set
        {
            lock (_gate)
            {
                if (_channel == value) return;
                // What was downloaded for another channel may not be wanted on this one.
                (_channel, _ready, _lastCheck, _hasFailed) = (value, null, null, false);
            }

            // Not at once, since passing over a choice also chooses it.
            _timer.Change(TimeSpan.FromSeconds(3), Poll);
        }
    }

    public void Restart()
    {
        lock (_gate) _restarts = _ready is not null;
        Restarting?.Invoke();
    }

    /// <summary>Starts the updater, which waits until this program has ended. Call it last.</summary>
    public void Dispose()
    {
        _timer.Dispose();
        lock (_gate)
        {
            if (_ready is not { } ready) return;
            ready.Manager.WaitExitThenApplyUpdates(ready.Version, silent: true, restart: _restarts);
            _ready = null;
        }
    }

    /// <summary>Looks for a new version and downloads it, unless that was done lately.</summary>
    internal async Task CheckIfDue()
    {
        UpdateChannel channel;
        lock (_gate)
        {
            if (_channel == UpdateChannel.Off || _isChecking || !CanUpdate || _isBusy() || _time.GetUtcNow() - _lastCheck < Between) return;
            (_isChecking, channel) = (true, _channel);
        }

        (UpdateManager, VelopackAsset)? found = null;
        var failed = false;
        try
        {
            var manager = _managerOf(channel == UpdateChannel.Beta);
            if (await manager.CheckForUpdatesAsync().ConfigureAwait(false) is { } update)
            {
                await manager.DownloadUpdatesAsync(update).ConfigureAwait(false);
                found = (manager, update.TargetFullRelease);
            }
        }
        catch (Exception)
        {
            // Whatever goes wrong here, PadShift itself works on. The user sees it in Settings.
            failed = true;
        }

        lock (_gate)
        {
            _isChecking = false;
            if (_channel != channel) return;
            // A failure is tried again at the next poll.
            _lastCheck = failed ? null : _time.GetUtcNow();
            if (_hasFailed == failed && found is null) return;
            (_hasFailed, _ready) = (failed, found ?? _ready);
        }

        Changed?.Invoke();
    }
}
