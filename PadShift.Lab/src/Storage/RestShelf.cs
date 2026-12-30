using System.Text.Json;

namespace PadShift.Lab.Storage;

/// <summary>The apps in which PadShift always rests or always stays on, as the user chose. UI thread only.</summary>
/// <remarks>Never part of a shared profile, since it tells which apps someone uses.</remarks>
internal sealed class RestShelf {
    private const int Version = 1;
    private readonly Dictionary<string, bool> _apps = [];
    private readonly string _file;
    private readonly bool _mayReplace = true;
    private readonly Action<IReadOnlyDictionary<string, bool>> _use;

    /// <param name="use">Gets all choices, now and after each change.</param>
    public RestShelf(LabFolder folder, List<string> problems, Action<IReadOnlyDictionary<string, bool>> use) {
        (_file, _use) = (Path.Combine(folder.Root, "rest.json"), use);
        if (!File.Exists(_file)) return;
        try {
            if (new FileInfo(_file).Length > LabFolder.LargestFile) throw new JsonException("The file is too large.");
            if (JsonSerializer.Deserialize<RestFile>(File.ReadAllText(_file), JsonSerializerOptions.Web) is not
                { Version: Version, Apps: { } apps }) throw new JsonException("The version or content is unknown.");
            _apps = apps;
            use(new Dictionary<string, bool>(_apps));
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) {
            _mayReplace = false;
            problems.Add($"rest.json was not used and is kept as it is: {e.Message}");
        }
    }

    public IEnumerable<string> Apps => _apps.Keys.Order(StringComparer.Ordinal);

    /// <summary>Whether PadShift rests in an app, or null when it decides itself.</summary>
    public bool? Of(string app) {
        return _apps.TryGetValue(app, out var rests) ? rests : null;
    }

    /// <returns>False when it could not be saved. It counts until PadShift is closed then.</returns>
    public bool Choose(string app, bool? rests) {
        if (rests is { } value) _apps[app] = value;
        else _apps.Remove(app);
        _use(new Dictionary<string, bool>(_apps));
        if (!_mayReplace) return false;
        try {
            LabFolder.WriteSafely(
                _file, JsonSerializer.Serialize(new RestFile(Version, _apps), JsonSerializerOptions.Web)
            );
            return true;
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            return false;
        }
    }

    /// <param name="Apps">Whether PadShift rests, by program file name in lower case.</param>
    private sealed record RestFile(int Version, Dictionary<string, bool>? Apps);
}
