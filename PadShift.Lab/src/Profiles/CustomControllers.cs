using PadShift.Core.Input;
using PadShift.Lab.Storage;

namespace PadShift.Lab.Profiles;

/// <summary>The controllers that the user gave a name, a look, and profiles of their own. UI thread only.</summary>
internal sealed class CustomControllers {
    private readonly List<ControllerType> _all;
    private readonly bool _canSave;
    private readonly LabFolder _folder;
    private readonly List<string> _problems;

    public CustomControllers(LabFolder folder, List<string> problems) {
        (_folder, _problems) = (folder, problems);
        var loaded = folder.LoadControllers(problems);
        (_all, _canSave) = (loaded ?? [], loaded is not null);
    }

    public IReadOnlyList<ControllerType> All => _all;

    /// <summary>The type whose profiles a device uses.</summary>
    public ControllerType Of(ControllerDevice device) {
        return _all.Find(c => c.Device == device.Key) ?? device.Kind;
    }

    /// <summary>Adds a controller, or replaces the one that was set up from the same device.</summary>
    public void Put(ControllerType controller) {
        var index = _all.IndexOf(controller);
        if (index < 0) _all.Add(controller);
        else _all[index] = controller;
        Save();
    }

    public void Remove(ControllerType controller) {
        _all.Remove(controller);
        Save();
    }

    /// <summary>Explains why a name cannot be used, or returns null.</summary>
    public string? NameProblem(string name, ControllerType renaming) {
        return name.Length == 0
            ? Texts.Of("custom_controllers.enter_a_name")
            : name.Length > ProfileLibrary.LongestName
                ? Texts.Of(
                    "custom_controllers.use_up_to_characters", ProfileLibrary.LongestName
                )
                : ControllerType.All.Concat(_all)
                                .Any(c => !c.Equals(renaming) && c.Name.Equals(name, StringComparison.OrdinalIgnoreCase)
                                )
                    ? Texts.Of("custom_controllers.that_name_is_already_in")
                    : null;
    }

    /// <summary>A free name from what the controller calls itself.</summary>
    public string SuggestName(string name) {
        var clean = string.Concat(name.Where(c => !char.IsControl(c))).Trim();
        var start = clean.Length > 0 ? clean : "Controller";
        for (var number = 1;; number++) {
            var end = number == 1 ? "" : $" {number}";
            var room = ProfileLibrary.LongestName - end.Length;
            // Cut at a whole word where there is one.
            var cut = start.Length <= room ? start.Length :
                start.LastIndexOf(' ', room) is > 0 and var space ? space : room;
            var suggested = start[..cut] + end;
            if (!ControllerType.All.Concat(_all).Any(c => c.Name.Equals(suggested, StringComparison.OrdinalIgnoreCase)))
                return suggested;
        }
    }

    private void Save() {
        try {
            if (!_canSave) throw new IOException(Texts.Of("custom_controllers.the_file_there_could_not"));
            _folder.SaveControllers(_all);
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            _problems.Add(Texts.Of("custom_controllers.your_controllers_are_not_saved", _folder.Root, e.Message));
        }
    }
}
