namespace PadShift.Core.Discovery;

/// <summary>The parts of a window to read again.</summary>
/// <param name="Whole">The entire window. <paramref name="Elements" /> is then empty.</param>
public readonly record struct DirtyMarks(bool Whole, IReadOnlyList<string> Elements);

/// <summary>
///     Records which parts of a window changed. A mark is state and not queued work, so any number of
///     events on one element costs one read. Too many marks merge into one for the whole window.
///     Safe to mark from event threads.
/// </summary>
public sealed class DirtyRegions(int capacity = 64) {
    private readonly HashSet<string> _elements = [];
    private readonly Lock _gate = new();
    private double _first = double.NaN;
    private double _last;
    private bool _whole;

    public int Count {
        get {
            lock (_gate) {
                return _whole ? 1 : _elements.Count;
            }
        }
    }

    public void Mark(string elementId, double now) {
        lock (_gate) {
            Touch(now);
            if (!_whole && _elements.Add(elementId) && _elements.Count > capacity) Merge();
        }
    }

    public void MarkAll(double now) {
        lock (_gate) {
            Touch(now);
            Merge();
        }
    }

    /// <summary>
    ///     Seconds until the marks should be read: after a quiet moment, but never later than
    ///     <paramref name="maximumWait" /> after the first change. Null when nothing is marked.
    /// </summary>
    public double? DueIn(double now, double quiet, double maximumWait) {
        lock (_gate) {
            if (double.IsNaN(_first)) return null;
            return Math.Max(0, Math.Min(_last + quiet, _first + maximumWait) - now);
        }
    }

    public DirtyMarks Take() {
        lock (_gate) {
            var taken = new DirtyMarks(_whole, [.. _elements.Order(StringComparer.Ordinal)]);
            _elements.Clear();
            _whole = false;
            _first = double.NaN;
            return taken;
        }
    }

    private void Touch(double now) {
        if (double.IsNaN(_first)) _first = now;
        _last = now;
    }

    private void Merge() {
        _whole = true;
        _elements.Clear();
    }
}
