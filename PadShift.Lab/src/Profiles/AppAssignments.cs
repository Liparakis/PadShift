using System.Collections.Immutable;
using PadShift.Core.Input;
using PadShift.Lab.Storage;

namespace PadShift.Lab.Profiles;

/// <summary>Which app uses which profile, for each controller type, as saved on disk. UI thread only.</summary>
/// <remarks>Kept apart from the profiles, so sharing a profile never tells which apps someone uses.</remarks>
internal sealed class AppAssignments(LabFolder folder, List<string> problems) {
    // Null when the file could not be read. It is then left as it is.
    private readonly Dictionary<string, ImmutableSortedDictionary<string, string>>? _saved = folder.LoadApps(problems);

    public ImmutableSortedDictionary<string, string> Of(ControllerType type) {
        return _saved?.GetValueOrDefault(type.Id) ?? ImmutableSortedDictionary<string, string>.Empty;
    }

    public void Save(ControllerType type, ImmutableSortedDictionary<string, string> apps) {
        if (_saved is null || apps == Of(type) || apps.SequenceEqual(Of(type))) return;
        folder.SaveApps(new Dictionary<string, ImmutableSortedDictionary<string, string>>(_saved) { [type.Id] = apps });
        _saved[type.Id] = apps;
    }
}
