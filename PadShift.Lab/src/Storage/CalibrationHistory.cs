using System.Globalization;
using System.Text.Json;
using PadShift.Core.Settings;

namespace PadShift.Lab.Storage;

/// <summary>What a calibration left behind. Only the values that a calibration can change.</summary>
/// <param name="Controller">ID of the controller type.</param>
/// <param name="IsStart">True for the values from before the first calibration.</param>
internal sealed record PastCalibration(
    DateTime At,
    string Controller,
    bool IsStart,
    Dictionary<string, double> Values
) {
    public string Name =>
        IsStart
            ? Texts.Of("calibration_history.before_the_first_test")
            : At.ToString("d MMM, HH:mm", CultureInfo.InvariantCulture);

    // Imported or damaged numbers are kept within the limits of each value.
    public LabSettings ApplyTo(LabSettings settings) {
        return Values.Aggregate(
            settings, (s, v) =>
                CalibrationHistory.Kept.Contains(v.Key) && double.IsFinite(v.Value) &&
                ParameterCatalog.Find(v.Key) is { } p
                    ? p.Apply(s, Math.Clamp(v.Value, p.Minimum, p.Maximum))
                    : s
        );
    }
}

/// <summary>The last calibrations of each controller type, to go back to one. Stays on this computer. UI thread only.</summary>
internal sealed class CalibrationHistory(string root) {
    private const int Version = 1, Most = 5, LargestFile = 64 * 1024;

    private readonly string _path = Path.Combine(root, "calibrations.json");

    // Null when the file cannot be used. It is then left alone.
    private List<PastCalibration>? _entries;
    private bool _isRead;

    /// <summary>The values a calibration can change, by their ID.</summary>
    public static IReadOnlyList<string> Kept { get; } = [
        "pointer.speed", "pointer.curve", "stick.left_inner", "stick.left_outer", "stick.right_inner",
        "stick.right_outer", "magnet.slowdown", "magnet.pull", "click.press", "click.release"
    ];

    /// <summary>Those to go back to from the current settings, the latest first.</summary>
    public IReadOnlyList<PastCalibration> For(string controller, LabSettings current) {
        return [
            .. (Read() ?? []).Where(e => e.Controller == controller && e.ApplyTo(current) != current)
                             .OrderByDescending(e => e.At)
        ];
    }

    /// <exception cref="IOException">It could not be saved.</exception>
    public void Add(string controller, LabSettings before, LabSettings after, DateTime now) {
        if (Read() is not { } entries) return;
        if (!entries.Exists(e => e.Controller == controller)) entries.Add(Of(before, true, now.AddTicks(-1)));
        entries.Add(Of(after, false, now));

        // The start stays, however many tests follow.
        foreach (var old in entries.Where(e => e.Controller == controller && !e.IsStart).OrderByDescending(e => e.At)
                                   .Skip(Most).ToList()) entries.Remove(old);
        LabFolder.WriteSafely(
            _path, JsonSerializer.Serialize(new HistoryFile(Version, entries), JsonSerializerOptions.Web)
        );

        PastCalibration Of(LabSettings settings, bool isStart, DateTime at) {
            return new PastCalibration(
                at, controller, isStart, Kept.ToDictionary(id => id, id => ParameterCatalog.Find(id)!.Get(settings))
            );
        }
    }

    private List<PastCalibration>? Read() {
        if (_isRead) return _entries;
        _isRead = true;
        if (!File.Exists(_path)) return _entries = [];
        try {
            if (new FileInfo(_path).Length <= LargestFile &&
                JsonSerializer.Deserialize<HistoryFile>(File.ReadAllText(_path), JsonSerializerOptions.Web) is
                    { Version: Version, Entries: { } entries })
                _entries = entries.FindAll(e => e is { Controller: not null, Values: not null });
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) {
            _entries = null;
        }

        return _entries;
    }

    private sealed record HistoryFile(int Version, List<PastCalibration>? Entries);
}
