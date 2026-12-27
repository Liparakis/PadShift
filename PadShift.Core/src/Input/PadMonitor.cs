namespace PadShift.Core.Input;

/// <summary>The latest controller reading, for showing it on screen. Never used to decide an action.</summary>
/// <remarks>
///     Written by the input thread and read by the UI thread. The lock only covers copying one small value,
///     so the input thread never waits for drawing.
/// </remarks>
public sealed class PadMonitor {
    private readonly Lock _lock = new();
    private volatile Battery? _battery;
    private volatile ControllerDevice? _device;
    private PadState _latest;

    /// <summary>The active controller, or null while none is connected.</summary>
    public ControllerDevice? Device {
        get => _device;
        set => _device = value;
    }

    /// <summary>Of the active controller, or null when it is not known.</summary>
    public Battery? Battery {
        get => _battery;
        set => _battery = value;
    }

    public PadState Latest {
        get {
            lock (_lock) {
                return _latest;
            }
        }
        set {
            lock (_lock) {
                _latest = value;
            }
        }
    }
}
