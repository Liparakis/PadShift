namespace PadShift.Core.Discovery;

/// <summary>
///     Notices when an app sends so many change events that listening is itself a cost. Safe to count
///     from event threads.
/// </summary>
public sealed class EventRateGuard(int limitPerSecond = 200) {
    private readonly Lock _gate = new();
    private int _count;
    private bool _flooded;
    private long _total;
    private double _windowStart;

    public long Total => Interlocked.Read(ref _total);

    public bool IsFlooded {
        get {
            lock (_gate) {
                return _flooded;
            }
        }
    }

    public void Count(double now) {
        Interlocked.Increment(ref _total);
        lock (_gate) {
            if (now - _windowStart >= 1) {
                _windowStart = now;
                _count = 0;
            }

            _flooded |= ++_count > limitPerSecond;
        }
    }

    public void Reset() {
        lock (_gate) {
            _flooded = false;
            _count = 0;
        }
    }
}
