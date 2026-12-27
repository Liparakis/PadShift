namespace PadShift.Core.Diagnostics;

public readonly record struct Summary(int Count, double Median, double P95, double Maximum) {
    public override string ToString() {
        return Count == 0 ? "no data" : $"{Median:F2} / {P95:F2} / {Maximum:F2} ms";
    }
}

/// <summary>Keeps the latest samples in a fixed buffer. Safe to add and read from different threads.</summary>
public sealed class RollingStatistics(int capacity = 512) {
    private readonly Lock _gate = new();
    private readonly double[] _samples = new double[capacity];
    private long _added;

    public void Add(double value) {
        lock (_gate) {
            _samples[_added++ % _samples.Length] = value;
        }
    }

    public void Clear() {
        lock (_gate) {
            _added = 0;
        }
    }

    public Summary Summarize() {
        double[] sorted;
        lock (_gate) {
            sorted = _samples[..(int) Math.Min(_added, _samples.Length)];
        }

        if (sorted.Length == 0) return default;
        Array.Sort(sorted);
        return new Summary(sorted.Length, sorted[sorted.Length / 2], sorted[(int) (sorted.Length * 0.95)], sorted[^1]);
    }
}
