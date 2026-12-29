using System.Text.Json;
using System.Text.Json.Serialization;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Storage;

/// <summary>Remembers how large the user wants everything, apart from pages and skins. UI thread only.</summary>
internal sealed class ViewShelf {
    private const int Version = 1, LargestFile = 4 * 1024;

    private static readonly JsonSerializerOptions Readable = new(JsonSerializerDefaults.Web) {
        WriteIndented = true, Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, false) }
    };

    private readonly string _path;
    private readonly List<string> _problems;

    public ViewShelf(string root, List<string> problems) {
        (_path, _problems) = (Path.Combine(root, "view.json"), problems);
        if (!File.Exists(_path)) return;
        try {
            if (new FileInfo(_path).Length > LargestFile) throw new JsonException("The file is too large.");
            if (JsonSerializer.Deserialize<ViewFile>(File.ReadAllText(_path), Readable) is not
                { Version: Version } file) throw new JsonException("The version is unknown.");
            var view = new ViewSize(file.Interface, file.Text, file.Density);
            if (!view.IsValid()) throw new JsonException("A size is out of range.");
            View = view;
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) {
            problems.Add($"view.json: {e.Message}");
        }
    }

    public ViewSize View { get; private set; } = ViewSize.Default;

    public void Keep(ViewSize view) {
        View = view;
        try {
            LabFolder.WriteSafely(
                _path, JsonSerializer.Serialize(
                    new ViewFile(Version, view.Interface, view.Text, view.Density), Readable
                )
            );
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            _problems.Add($"view.json: {e.Message}");
        }
    }

    private sealed record ViewFile(int Version, int Interface, int Text, Density Density);
}
