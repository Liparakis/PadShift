using System.Collections.Immutable;
using System.Numerics;
using System.Text.Json;
using PadShift.Lab.Shell;
using PadShift.Core.Actions;
using PadShift.Core.Discovery;
using PadShift.Core.Habits;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Core.Typing;
using PadShift.Lab.Arrangement;
using PadShift.Platform.Windows.Updates;

namespace PadShift.Lab.Storage;

/// <summary>
/// The lab's files: one JSON file for each profile, in a folder for its controller type, the window's layout, marked moments, and what reading each app
/// cost, and habits, which hold item names only as keyed hashes. Nothing here contains window titles, target names, or anything typed. UI thread only.
/// </summary>
internal sealed class LabFolder {
    private const int CostsVersion = 1;
    private const int LastUsedVersion = 1;
    private const int AppVersion = 1;
    private const int ControllersVersion = 1;
    private const int LayoutVersion = 1;
    private const int ActionsVersion = 1;
    private const int HabitsVersion = 1;

    private const int AppsVersion = 1;

    // Every item and routine takes about 80 bytes.
    private const int LargestHabits = 1024 * 1024;
    public const int LargestFile = 256 * 1024;
    private static readonly JsonSerializerOptions Readable = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly string _configurations;
    private readonly string _marks;
    private readonly string _costs;
    private readonly string _lastUsed;
    private readonly string _app;
    private readonly string _controllers;
    private readonly string _layout;
    private readonly string _actions;
    private readonly string _habits;
    private readonly string _apps;
    private bool _mayReplaceHabits = true;

    public LabFolder(string root) {
        Root = root;
        _configurations = Path.Combine(root, "configurations");
        _marks = Path.Combine(root, "marks.jsonl");
        _costs = Path.Combine(root, "app-costs.json");
        _lastUsed = Path.Combine(root, "last-used.json");
        _app = Path.Combine(root, "app.json");
        _controllers = Path.Combine(root, "controllers.json");
        _layout = Path.Combine(root, "layout.json");
        _actions = Path.Combine(root, "actions.json");
        _habits = Path.Combine(root, "habits.json");
        _apps = Path.Combine(root, "apps.json");
        Scripts = Path.Combine(root, "scripts");
        Directory.CreateDirectory(_configurations);
    }

    public string Root { get; }

    /// <summary>The folder with the files of custom actions that are scripts.</summary>
    public string Scripts { get; }

    private sealed record CostsFile(int Version, Dictionary<string, CostRecord> Apps);

    /// <param name="Profiles">Profile name by controller type ID.</param>
    private sealed record LastUsedFile(int Version, Dictionary<string, string> Profiles);

    /// <param name="Theme">Name of the app's theme.</param>
    /// <param name="Accent">A hue, or -1 for none.</param>
    /// <param name="Keyboard">A name from <see cref="KeyboardStyles"/>.</param>
    private sealed record AppFile(
        int Version,
        string? Theme,
        string? Keyboard = null,
        int? StickSpeed = null,
        float? KeyboardX = null,
        float? KeyboardY = null,
        int? KeyboardSize = null,
        int? KeyboardOpacity = null,
        int? Accent = null,
        bool? Glass = null,
        string? Updates = null,
        string? Language = null
    );

    private static readonly (string Name, KeyboardStyle Style)[] KeyboardStyles = [
        ("key_by_key", KeyboardStyle.OneByOne), ("two_sticks", KeyboardStyle.TwoSticks),
        ("radial", KeyboardStyle.Radial)
    ];

    private static readonly (string Name, UpdateChannel Channel)[] UpdateNames =
        [("off", UpdateChannel.Off), ("release", UpdateChannel.Release), ("beta", UpdateChannel.Beta)];

    // Read once, since the theme and the keyboard share the file. UI thread only.
    private AppFile? _appFile;

    /// <param name="Device">See <see cref="ControllerDevice.Key"/>.</param>
    /// <param name="Look">ID of the built-in type it looks like.</param>
    /// <param name="Extras">Names of its extra buttons.</param>
    private sealed record ControllerEntry(string? Device, string? Name, string? Look, List<string>? Extras);

    private sealed record ControllersFile(int Version, List<ControllerEntry>? Controllers);

    /// <param name="Pieces">Where a widget is, by its ID. Only those that the user changed.</param>
    private sealed record LayoutFile(int Version, Dictionary<string, Place>? Pieces);

    /// <summary>The places the user gave to widgets, or null when the file cannot be used and must not be replaced.</summary>
    public Dictionary<string, Place>? LoadLayout(List<string> problems) {
        if (!File.Exists(_layout)) return [];
        try {
            if (new FileInfo(_layout).Length > LargestFile) throw new JsonException("The file is too large.");
            if (JsonSerializer.Deserialize<LayoutFile>(File.ReadAllText(_layout), Readable) is
                { Version: LayoutVersion, Pieces: { } pieces }) return pieces;
            throw new JsonException("The version is unknown.");
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) {
            problems.Add($"layout.json was not used and is kept as it is: {e.Message}");
            return null;
        }
    }

    public void SaveLayout(IReadOnlyDictionary<string, Place> pieces) =>
        WriteSafely(_layout, JsonSerializer.Serialize(new LayoutFile(LayoutVersion, new(pieces)), Readable));

    /// <param name="Key">What the item names were hashed with, in base 64.</param>
    /// <param name="Items">How often an item was clicked and passed, by its hash.</param>
    private sealed record HabitsFile(
        int Version,
        bool IsOn,
        string? Key,
        double Speed,
        double Hold,
        Dictionary<string, int[]>? Items
    );

    public void LoadHabits(HabitMemory memory, List<string> problems) {
        if (!File.Exists(_habits)) return;
        try {
            if (new FileInfo(_habits).Length > LargestHabits) throw new JsonException("The file is too large.");
            if (JsonSerializer.Deserialize<HabitsFile>(File.ReadAllText(_habits), Readable) is not
                { Version: HabitsVersion, Key: { } key, Items: { } items } file)
                throw new JsonException("The version is unknown.");
            if (items.Values.Any(i => i is not [_, _])) throw new JsonException("An item is not complete.");
            memory.Import(
                Convert.FromBase64String(key),
                items.Select(i => KeyValuePair.Create(i.Key, new Habit(i.Value[0], i.Value[1])))
            );
            memory.Coach.Set(new Tuning(file.Speed, file.Hold));
            memory.IsOn = file.IsOn;
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or FormatException
                                        or ArgumentException) {
            _mayReplaceHabits = false;
            problems.Add($"habits.json was not used and is kept as it is: {e.Message}");
        }
    }

    public void SaveHabits(HabitMemory memory) {
        if (!_mayReplaceHabits) return;
        var (key, habits) = memory.Export();
        var tuning = memory.Coach.Tuning;
        WriteSafely(
            _habits, JsonSerializer.Serialize(
                new HabitsFile(
                    HabitsVersion, memory.IsOn, Convert.ToBase64String(key), tuning.Speed, tuning.Hold,
                    habits.ToDictionary(h => h.Key, h => (int[]) [h.Value.Clicked, h.Value.Passed])
                ), JsonSerializerOptions.Web
            )
        );
    }

    private sealed record ActionEntry(string? Id, string? Name, string? Kind, string? Target);

    private sealed record ActionsFile(int Version, List<ActionEntry>? Actions);

    public static string ExtensionOf(ActionKind kind) =>
        kind switch { ActionKind.Cmd => ".cmd", ActionKind.Bash => ".sh", _ => ".cs" };

    /// <summary>The custom actions, or null when the file cannot be used and must not be replaced.</summary>
    public List<CustomAction>? LoadActions(List<string> problems) {
        if (!File.Exists(_actions)) return [];
        try {
            if (new FileInfo(_actions).Length > LargestFile) throw new JsonException("The file is too large.");
            if (JsonSerializer.Deserialize<ActionsFile>(File.ReadAllText(_actions), Readable) is
                { Version: ActionsVersion, Actions: { } entries }) return entries.ConvertAll(Read);
            throw new JsonException("The version is unknown.");
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) {
            problems.Add($"actions.json was not used and is kept as it is: {e.Message}");
            return null;
        }

        static CustomAction Read(ActionEntry entry) {
            if (entry is not { Id: { } id, Name: { Length: > 0 and <= 100 } name, Target: { Length: > 0 } target } ||
                !CustomAction.IsId(id)) throw new JsonException("An action is not complete.");
            var kind = Enum.GetValues<ActionKind>().Where(k => k.ToString().ToLowerInvariant() == entry.Kind)
                           .Cast<ActionKind?>().FirstOrDefault() ??
                       throw new JsonException($"{name} is of an unknown kind.");
            var action = new CustomAction(id, name, kind, target);

            if (kind == ActionKind.Sequence && ActionSequence.Parse(target) is null)
                throw new JsonException($"{name} has unusual steps.");

            // The file name becomes part of a command, so it is never anything but what PadShift makes itself.
            if (action.IsScript && !(target.EndsWith(ExtensionOf(kind), StringComparison.Ordinal) &&
                                     target[..^ExtensionOf(kind).Length].All(char.IsAsciiLetterOrDigit))) {
                throw new JsonException($"{name} has an unusual script file.");
            }

            return action;
        }
    }

    public void SaveActions(IEnumerable<CustomAction> actions) => WriteSafely(
        _actions, JsonSerializer.Serialize(
            new ActionsFile(
                ActionsVersion,
                [.. actions.Select(a => new ActionEntry(a.Id, a.Name, a.Kind.ToString().ToLowerInvariant(), a.Target))]
            ), Readable
        )
    );

    public void CreateScript(string name, string text) {
        Directory.CreateDirectory(Scripts);
        using var writer = new StreamWriter(new FileStream(Path.Combine(Scripts, name), FileMode.CreateNew));
        writer.Write(text);
    }

    /// <summary>The controllers that the user set up, or null when the file cannot be used and must not be replaced.</summary>
    public List<ControllerType>? LoadControllers(List<string> problems) {
        if (!File.Exists(_controllers)) return [];
        try {
            if (new FileInfo(_controllers).Length > LargestFile) throw new JsonException("The file is too large.");
            if (JsonSerializer.Deserialize<ControllersFile>(File.ReadAllText(_controllers), Readable) is not
                { Version: ControllersVersion, Controllers: { } entries }) {
                throw new JsonException("The version is unknown.");
            }

            return entries.ConvertAll(Read);
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) {
            problems.Add($"controllers.json was not used and is kept as it is: {e.Message}");
            return null;
        }

        static ControllerType Read(ControllerEntry entry) {
            // The device becomes a folder name.
            if (entry is not { Device: { Length: > 0 and <= 64 } device, Name: { Length: > 0 and <= 100 } name } ||
                !device.All(char.IsAsciiHexDigitLower)) {
                throw new JsonException("A controller has no valid device or name.");
            }

            var look = ControllerType.All.FirstOrDefault(t => t.Id == entry.Look) ??
                       throw new JsonException($"{name} has an unknown look.");
            var extras = (entry.Extras ?? []).ConvertAll(id =>
                PadControls.Find(id) ?? throw new JsonException($"{name} has an unknown button.")
            );
            return ControllerType.Custom(device, name, look, extras);
        }
    }

    public void SaveControllers(IEnumerable<ControllerType> controllers) => WriteSafely(
        _controllers, JsonSerializer.Serialize(
            new ControllersFile(
                ControllersVersion,
                [
                    .. controllers.Select(c => new ControllerEntry(
                            c.Device, c.Name, c.Look.Id, [.. c.Extras.Select(PadControls.IdOf)]
                        )
                    )
                ]
            ), Readable
        )
    );

    /// <summary>Reads all profiles of a controller type by name. A file that cannot be used is reported and left alone.</summary>
    public List<LabConfiguration> LoadConfigurations(ControllerType controller, List<string> problems) {
        var loaded = new List<LabConfiguration>();
        var folder = FolderOf(controller);
        if (!Directory.Exists(folder)) return loaded;
        foreach (var path in Directory.EnumerateFiles(folder, "*.json").Order(StringComparer.OrdinalIgnoreCase)) {
            try {
                if (new FileInfo(path).Length > LargestFile)
                    throw new ConfigurationFormatException("The file is too large.");
                loaded.Add(
                    ConfigurationFormat.Read(File.ReadAllText(path)) with {
                        Name = Path.GetFileNameWithoutExtension(path)
                    }
                );
            } catch (Exception e) when
                (e is IOException or UnauthorizedAccessException or ConfigurationFormatException) {
                problems.Add($"{controller.Name}, {Path.GetFileName(path)}: {e.Message}");
            }
        }

        return loaded;
    }

    public void Save(ControllerType controller, LabConfiguration configuration) {
        Directory.CreateDirectory(FolderOf(controller));
        WriteSafely(PathOf(controller, configuration.Name), ConfigurationFormat.Write(configuration));
    }

    public void Delete(ControllerType controller, string name) => File.Delete(PathOf(controller, name));

    /// <summary>Moves an existing file out of the way of a new profile, so nothing is overwritten.</summary>
    public void SetAside(ControllerType controller, string name) {
        var path = PathOf(controller, name);
        if (File.Exists(path)) File.Move(path, $"{path}.{DateTime.UtcNow:yyyyMMddHHmmssfff}.unreadable");
    }

    /// <summary>The profile last chosen for each controller type ID.</summary>
    public Dictionary<string, string> LoadLastUsed(List<string> problems) {
        if (!File.Exists(_lastUsed)) return [];
        try {
            if (JsonSerializer.Deserialize<LastUsedFile>(File.ReadAllText(_lastUsed), Readable) is
                { Version: LastUsedVersion, Profiles: { } profiles }) {
                return profiles;
            }

            problems.Add("last-used.json has an unknown version and was not used.");
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) {
            problems.Add($"last-used.json: {e.Message}");
        }

        return [];
    }

    public void SaveLastUsed(Dictionary<string, string> profiles) =>
        WriteSafely(_lastUsed, JsonSerializer.Serialize(new LastUsedFile(LastUsedVersion, profiles), Readable));

    /// <param name="Controllers">By controller type ID: the profile name for each app.</param>
    private sealed record AppsFile(int Version, Dictionary<string, Dictionary<string, string>>? Controllers);

    /// <summary>Which app uses which profile, or null when the file could not be read.</summary>
    public Dictionary<string, ImmutableSortedDictionary<string, string>>? LoadApps(List<string> problems) {
        if (!File.Exists(_apps)) return [];
        try {
            if (new FileInfo(_apps).Length > LargestFile) throw new JsonException("The file is too large.");
            if (JsonSerializer.Deserialize<AppsFile>(File.ReadAllText(_apps), Readable) is not
                    { Version: AppsVersion, Controllers: { } controllers } ||
                controllers.Values.Any(a => a is null || a.Values.Contains(null!)))
                throw new JsonException("The version or content is unknown.");
            return controllers.ToDictionary(c => c.Key, c => c.Value.ToImmutableSortedDictionary());
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) {
            problems.Add($"apps.json was not used and is kept as it is: {e.Message}");
            return null;
        }
    }

    public void SaveApps(Dictionary<string, ImmutableSortedDictionary<string, string>> apps) =>
        WriteSafely(
            _apps,
            JsonSerializer.Serialize(
                new AppsFile(
                    AppsVersion,
                    apps.Where(a => a.Value.Count > 0).ToDictionary(a => a.Key, a => a.Value.ToDictionary())
                ), Readable
            )
        );

    /// <summary>The app's theme, accent, and glass. What was never saved is null.</summary>
    public (string? Name, int? Accent, bool? IsGlass) LoadTheme(List<string> problems) {
        var file = ReadApp(problems);
        if (file.Accent is not { } accent || AccentColor.IsValid(accent)) return (file.Theme, file.Accent, file.Glass);
        problems.Add("app.json has an unknown accent color, so the usual one is used.");
        return (file.Theme, null, file.Glass);
    }

    public void SaveTheme(string theme, int accent, bool isGlass) =>
        SaveApp((_appFile ?? new AppFile(AppVersion, null)) with { Theme = theme, Accent = accent, Glass = isGlass });

    /// <summary>Saves the theme, or says why that did not work.</summary>
    public void KeepTheme(Theme theme, List<string> problems) {
        try {
            SaveTheme(theme.Name, theme.AccentHue, theme.IsGlass);
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            problems.Add(Texts.Of("app_window.the_theme_was_not_saved", e.Message));
        }
    }

    /// <summary>The ID of the language, or null when none was chosen.</summary>
    public string? LoadLanguage(List<string> problems) => ReadApp(problems).Language;

    public void SaveLanguage(string id) => SaveApp((_appFile ?? new AppFile(AppVersion, null)) with { Language = id });

    /// <summary>Which new versions the user wants. Off until it was chosen.</summary>
    public UpdateChannel LoadUpdates(List<string> problems) {
        var name = ReadApp(problems).Updates;
        if (UpdateNames.FirstOrDefault(u => u.Name == name) is { Name: not null } known) return known.Channel;
        if (name is not null) problems.Add("app.json has an unknown choice of updates, so they are off.");
        return UpdateChannel.Off;
    }

    public void SaveUpdates(UpdateChannel channel) =>
        SaveApp(
            (_appFile ?? new AppFile(AppVersion, null)) with {
                Updates = UpdateNames.First(u => u.Channel == channel).Name
            }
        );

    public KeyboardChoice LoadKeyboard(List<string> problems) {
        var file = ReadApp(problems);
        var choice = KeyboardChoice.Default;
        if (KeyboardStyles.Any(s => s.Name == file.Keyboard))
            choice = choice with { Style = KeyboardStyles.First(s => s.Name == file.Keyboard).Style };
        else if (file.Keyboard is not null)
            problems.Add("app.json has an unknown keyboard style, so the first one is used.");
        if (file.StickSpeed is >= KeyboardChoice.Slowest and <= KeyboardChoice.Fastest and var speed)
            choice = choice with { StickSpeed = speed };
        else if (file.StickSpeed is not null)
            problems.Add("app.json has a stick speed out of range, so the normal one is used.");
        if (file.KeyboardSize is { } size)
            choice = choice with { Size = Math.Clamp(size, KeyboardChoice.Smallest, KeyboardChoice.Largest) };
        if (file.KeyboardOpacity is { } opacity)
            choice = choice with {
                Opacity = Math.Clamp(opacity, KeyboardChoice.FaintestOpacity, KeyboardChoice.FullOpacity)
            };
        if (file is { KeyboardX: >= 0 and <= 1 and var x, KeyboardY: >= 0 and <= 1 and var y })
            choice = choice with { Place = new Vector2(x, y) };
        else if (file.KeyboardX is not null || file.KeyboardY is not null)
            problems.Add("app.json has a place for the keyboard outside the screen, so it was not used.");
        return choice;
    }

    /// <summary>Saves how the user types if it changed since it was read or saved.</summary>
    public void KeepKeyboard(KeyboardChoice choice, List<string> problems) {
        var file = _appFile ?? new AppFile(AppVersion, null);
        var name = KeyboardStyles.First(s => s.Style == choice.Style).Name;
        var changed = file with {
            Keyboard = name, StickSpeed = choice.StickSpeed, KeyboardX = choice.Place?.X, KeyboardY = choice.Place?.Y,
            KeyboardSize = choice.Size, KeyboardOpacity = choice.Opacity
        };
        if (changed == file || (choice == KeyboardChoice.Default && file.Keyboard is null)) return;
        try {
            SaveApp(changed);
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            problems.Add($"The keyboard style was not saved: {e.Message}");
        }
    }

    // Remembered even when writing fails, so a full disk is not tried again every few seconds.
    private void SaveApp(AppFile file) => WriteSafely(_app, JsonSerializer.Serialize(_appFile = file, Readable));

    private AppFile ReadApp(List<string> problems) {
        if (_appFile is not null) return _appFile;
        _appFile = new AppFile(AppVersion, null);
        if (!File.Exists(_app)) return _appFile;
        try {
            if (JsonSerializer.Deserialize<AppFile>(File.ReadAllText(_app), Readable) is
                { Version: AppVersion } file) _appFile = file;
            else problems.Add("app.json has an unknown version and was not used.");
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) {
            problems.Add($"app.json: {e.Message}");
        }

        return _appFile;
    }

    /// <summary>Saves the settings and timings of a moment worth discussing.</summary>
    public void Mark(ControllerType controller, string configuration, LabSession session, DateTimeOffset time) {
        var settings = session.Settings;
        var line = JsonSerializer.Serialize(
            new {
                time,
                controller = controller.Id,
                configuration,
                abilities = session.Abilities.ToString(),
                changed = ParameterCatalog.All.Where(p => p.Get(settings) != p.Default)
                                          .ToDictionary(p => p.Id, p => p.Get(settings)),
                processing = session.Timings.Processing.Summarize(),
                decision = session.Timings.Decision.Summarize(),
                check = session.Timings.Verification.Summarize(),
                highlight = session.Timings.Highlight.Summarize(),
                usage = session.Usage,
            }, JsonSerializerOptions.Web
        );
        File.AppendAllText(_marks, line + Environment.NewLine);
    }

    public void LoadCosts(CostLedger ledger, List<string> problems) {
        if (!File.Exists(_costs)) return;
        try {
            var file = JsonSerializer.Deserialize<CostsFile>(File.ReadAllText(_costs), Readable);
            if (file is { Version: CostsVersion, Apps: not null }) ledger.ImportApps(file.Apps);
            else problems.Add("app-costs.json has an unknown version and was not used.");
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) {
            problems.Add($"app-costs.json: {e.Message}");
        }
    }

    public void SaveCosts(CostLedger ledger) =>
        WriteSafely(_costs, JsonSerializer.Serialize(new CostsFile(CostsVersion, new(ledger.ExportApps())), Readable));

    private string PathOf(ControllerType controller, string name) => Path.Combine(FolderOf(controller), name + ".json");

    // The last part of the ID, since a colon and a slash cannot be in a folder name.
    private string FolderOf(ControllerType controller) => Path.Combine(
        _configurations, controller.Id[(controller.Id.LastIndexOf('/') + 1)..]
    );

    // An interrupted write leaves the previous file untouched.
    internal static void WriteSafely(string path, string text) {
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, text);
        File.Move(temporary, path, overwrite: true);
    }
}
