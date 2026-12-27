using System.Collections.Immutable;
using System.Globalization;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Lab.Storage;

namespace PadShift.Lab.Profiles;

/// <summary>
///     All profiles of every controller type. The connected type drives the session, while the app may
///     show and edit another one.
/// </summary>
/// <remarks>
///     UI thread only. Changes live in memory at once. <see cref="Flush()" /> writes the difference to disk,
///     so holding a direction does not write a file for every step.
/// </remarks>
internal sealed class ProfileLibrary {
    public const string DefaultName = "Default";
    public const int LongestName = 18;
    private const int MostUndoSteps = 50;

    private static readonly LabConfiguration BuiltIn = new(
        DefaultName, StarterProfile.Abilities, StarterProfile.Settings
    );

    private static readonly HashSet<string> ReservedNames = new(
        ["CON", "PRN", "AUX", "NUL", .. Enumerable.Range(0, 10).SelectMany(i => (string[]) [$"COM{i}", $"LPT{i}"])],
        StringComparer.OrdinalIgnoreCase
    );

    private readonly AppAssignments _apps;

    private readonly LabFolder _folder;
    private readonly List<(Contents Before, string What)> _history = [];
    private readonly Dictionary<string, string> _lastUsed;
    private readonly List<string> _problems;
    private readonly LabSession _session;
    private readonly Dictionary<ControllerType, Shelf> _shelves = [];
    private string? _appInFront;
    private string? _lastFailure;

    public ProfileLibrary(LabFolder folder, LabSession session, ControllerType connected, List<string> problems) {
        (_folder, _session, _problems) = (folder, session, problems);
        _lastUsed = folder.LoadLastUsed(problems);
        _apps = new AppAssignments(folder, problems);
        Controllers = new CustomControllers(folder, problems);
        Connected = Shown = connected;
        Apply();
    }

    public CustomControllers Controllers { get; }

    /// <summary>The type in the user's hands, or the last one that was.</summary>
    public ControllerType Connected { get; private set; }

    /// <summary>The type whose profiles the app shows and edits.</summary>
    public ControllerType Shown { get; private set; }

    public IReadOnlyList<LabConfiguration> Profiles => ShelfOf(Shown).Contents.Profiles;
    public LabConfiguration Current => ShelfOf(Shown).Contents.Current;

    /// <summary>What the session uses: the profile of the app in front, or else the general one.</summary>
    /// <remarks>In PadShift's own window it is the shown one, so a change can be felt at once.</remarks>
    public LabConfiguration Active => InUse(ShelfOf(Connected).Contents);

    public bool CanUndo => _history.Count > 0;

    public event Action? Changed;

    /// <summary>The apps that use a profile of the shown controller.</summary>
    public IEnumerable<string> AppsOf(string profile) {
        return ShelfOf(Shown).Contents.Apps.Where(a => a.Value == profile).Select(a => a.Key);
    }

    /// <summary>The profile that an app, or a kind of apps, has of its own, or null.</summary>
    public string? ProfileOf(string app) {
        return ShelfOf(Shown).Contents.Apps.GetValueOrDefault(app);
    }

    /// <summary>Uses the profile of the app that came to the front. Null means PadShift itself.</summary>
    public void Follow(string? app) {
        if (app == _appInFront) return;
        Sync();
        _appInFront = app;
        Apply();
    }

    /// <summary>
    ///     Gives the current profile to an app or a kind of apps, or takes it back. A profile with apps is only used in
    ///     them.
    /// </summary>
    public void ToggleApp(string app) {
        Edit(
            Texts.Of("profile_library.apps_of_the_profile"), c => {
                var name = c.CurrentName;
                if (name == DefaultName) return c;
                var apps = c.Apps.GetValueOrDefault(app) == name ? c.Apps.Remove(app) : c.Apps.SetItem(app, name);
                var isBase = c.BaseName == name;
                return c with {
                    Apps = apps, BaseName = !apps.ContainsValue(name) ? name : isBase ? DefaultName : c.BaseName
                };
            }
        );
    }

    public int CountOf(ControllerType type) {
        return ShelfOf(type).Contents.Profiles.Count;
    }

    public void Connect(ControllerType type) {
        if (type == Connected) return;
        Sync();
        Connected = type;
        Show(type);
        Apply();
        _session.Announce($"{type.Name}: {Active.Name}");
    }

    /// <summary>Saves a controller that the user set up. A new one starts with a copy of the profiles in use.</summary>
    public void SetUp(ControllerType controller) {
        Sync();
        var start = ShelfOf(Connected).Contents;
        Controllers.Put(controller);
        var contents = ShelfOf(controller).Contents;
        if (contents.Profiles is [var only] && only == BuiltIn) Put(controller, start);
        if (Connected == controller) Connected = controller;
        if (Shown == controller) Shown = controller;
        Changed?.Invoke();
    }

    /// <summary>Forgets a controller that the user set up. Its profiles stay on disk, for when it is set up again.</summary>
    public void Forget(ControllerType controller) {
        Flush();
        Controllers.Remove(controller);
        if (Connected == controller) Connect(controller.Look);
        else if (Shown == controller) Show(Connected);
        else Changed?.Invoke();
    }

    public void Show(ControllerType type) {
        if (type != Shown) _history.Clear();
        Shown = type;
        Changed?.Invoke();
    }

    /// <summary>Gives the session the active profile, for example after something else changed its settings.</summary>
    public void Apply() {
        _session.Settings = Active.Settings;
        _session.Abilities = Active.Abilities;
    }

    public void Select(string name) {
        Edit(Texts.Of("profile_library.profile_selected"), c => c.WithChosen(name));
    }

    public void Change(string what, Func<LabConfiguration, LabConfiguration> change) {
        Edit(what, c => c with { Profiles = c.Profiles.Replace(c.Current, change(c.Current)) });
    }

    /// <summary>Gives the profile in use everything PadShift comes with. Works however badly it is set up, and can be undone.</summary>
    public void ResetActive() {
        var name = Active.Name;
        Show(Connected);
        Select(name);
        Change(
            Texts.Of("common.reset"),
            p => p with { Settings = StarterProfile.Settings, Abilities = StarterProfile.Abilities }
        );
    }

    /// <summary>Changes the active profile from the lab tools. A slider sends too many steps to undo one by one.</summary>
    public void Tune(Func<LabSettings, LabSettings> change) {
        var contents = ShelfOf(Connected).Contents;
        Put(
            Connected, WithFollowers(
                contents, contents with {
                    Profiles = contents.Profiles.Replace(Active, Active with { Settings = change(Active.Settings) })
                }
            )
        );
        _history.Clear();
        Changed?.Invoke();
    }

    /// <summary>Chooses the next or previous general profile of the connected controller.</summary>
    public void Step(int direction) {
        Sync();
        if (Shown != Connected) Show(Connected);
        if (_appInFront is { } app && ShelfOf(Connected).Contents.OwnerOf(app) is { } own) {
            _session.Announce(Texts.Of("profile_library.uses_its_own_profile", AppNames.Of(app), own));
            return;
        }

        var contents = ShelfOf(Connected).Contents;
        var general = contents.Profiles.FindAll(p => !contents.HasApps(p.Name));
        var index = general.IndexOf(contents.Named(contents.BaseName));
        Select(general[(index + direction + general.Count) % general.Count].Name);
        _session.Announce(Texts.Of("profile_library.profile", Active.Name));
    }

    public void Create(string name, LabConfiguration source) {
        Edit(
            Texts.Of("profile_library.profile_created"),
            c => (c with { Profiles = Sort(c.Profiles.Add(source with { Name = name })) }).WithChosen(name)
        );
    }

    /// <summary>
    ///     Adds a profile from outside to the shown controller and selects it. One with the same content is not added
    ///     twice.
    /// </summary>
    public (string Name, bool IsNew) Import(LabConfiguration incoming) {
        incoming = incoming with { Follows = false };
        if (Shown == Connected) Sync();
        if (Profiles.FirstOrDefault(p => Content(p) == Content(incoming)) is { } known) {
            Select(known.Name);
            return (known.Name, false);
        }

        var name = FreeName(incoming.Name);
        Create(name, incoming);
        return (name, true);

        static string Content(LabConfiguration profile) {
            return ConfigurationFormat.Write(profile with { Name = "", Follows = false });
        }
    }

    // The name becomes a file name, so one from outside is cleaned first.
    private string FreeName(string wanted) {
        var clean = string.Concat(wanted.Where(IsAllowedInName).Take(LongestName)).Trim(' ', '.');
        if (NameProblem(clean) is null) return clean;
        if (!Profiles.Any(p => p.Name.Equals(clean, StringComparison.OrdinalIgnoreCase))) return SuggestName();
        for (var number = 2;; number++) {
            var ending = string.Create(CultureInfo.InvariantCulture, $" {number}");
            var name = clean[..Math.Min(clean.Length, LongestName - ending.Length)] + ending;
            if (NameProblem(name) is null) return name;
        }
    }

    private static bool IsAllowedInName(char letter) {
        return char.IsLetterOrDigit(letter) || "-_. ".Contains(letter);
    }

    public void Rename(string from, string to) {
        Edit(
            Texts.Of("profile_library.profile_renamed"), c => new Contents(
                Sort(c.Profiles.ConvertAll(p => p.Name == from ? p with { Name = to } : p)),
                c.CurrentName == from ? to : c.CurrentName, c.BaseName == from ? to : c.BaseName,
                c.Apps.SetItems(c.Apps.Where(a => a.Value == from).Select(a => KeyValuePair.Create(a.Key, to)))
            )
        );
    }

    public void Delete(string name) {
        if (name == DefaultName) return;
        Edit(
            Texts.Of("profile_library.profile_deleted"), c => new Contents(
                c.Profiles.RemoveAll(p => p.Name == name), c.CurrentName == name ? DefaultName : c.CurrentName,
                c.BaseName == name ? DefaultName : c.BaseName,
                c.Apps.RemoveRange(c.Apps.Where(a => a.Value == name).Select(a => a.Key))
            )
        );
    }

    /// <summary>Returns what was undone, or null.</summary>
    public string? Undo() {
        if (_history.Count == 0) return null;
        var (before, what) = _history[^1];
        _history.RemoveAt(_history.Count - 1);
        Put(Shown, before);
        Changed?.Invoke();
        return what;
    }

    /// <summary>Explains why a name cannot be used, or returns null. A name is also a file name.</summary>
    public string? NameProblem(string name, string? renaming = null) {
        if (name.Length == 0) return Texts.Of("profile_library.enter_a_name");
        if (name.Length > LongestName) return Texts.Of("profile_library.use_up_to_characters", LongestName);
        if (!name.All(IsAllowedInName)) return Texts.Of("profile_library.use_letters_numbers_spaces_and");
        if (name[^1] == '.' || ReservedNames.Contains(name.Split('.')[0]))
            return Texts.Of("profile_library.windows_cannot_save_that_name");
        return Profiles.Any(p => p.Name != renaming && p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            ? Texts.Of("profile_library.that_name_is_already_in")
            : null;
    }

    /// <summary>A free name to start from, so a new profile can be saved without typing.</summary>
    public string SuggestName() {
        for (var number = 1;; number++) {
            var name = string.Create(CultureInfo.InvariantCulture, $"Profile {number}");
            if (NameProblem(name) is null) return name;
        }
    }

    /// <summary>Takes over abilities that were turned on or off with the controller.</summary>
    public void Sync() {
        var (contents, abilities) = (ShelfOf(Connected).Contents, _session.Abilities);
        var active = InUse(contents);
        if (active.Abilities == abilities) return;
        if (Shown == Connected) Remember(contents, Texts.Of("profile_library.movement"));
        Put(
            Connected,
            WithFollowers(
                contents,
                contents with { Profiles = contents.Profiles.Replace(active, active with { Abilities = abilities }) }
            )
        );
        Changed?.Invoke();
    }

    /// <summary>Writes every unsaved change. What could not be written is tried again next time.</summary>
    public void Flush() {
        try {
            foreach (var (type, shelf) in _shelves) {
                Flush(type, shelf);
                _apps.Save(type, shelf.Contents.Apps);
            }

            _lastFailure = null;
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            if (_lastFailure == e.Message) return;
            _lastFailure = e.Message;
            _problems.Add(Texts.Of("profile_library.profiles_are_not_saved_in", _folder.Root, e.Message));
            Changed?.Invoke();
        }
    }

    private void Flush(ControllerType type, Shelf shelf) {
        foreach (var profile in shelf.Contents.Profiles) {
            var isKnown = shelf.Saved.TryGetValue(profile.Name, out var saved);
            if (isKnown ? saved == profile : profile == BuiltIn) continue;

            // An unknown file with this name could not be read before. It is kept under another name.
            if (!isKnown) _folder.SetAside(type, profile.Name);
            _folder.Save(type, profile);
            shelf.Saved.Remove(profile.Name);
            shelf.Saved[profile.Name] = profile;
        }

        // Written before anything is deleted, so an interrupted rename leaves two profiles and never none.
        foreach (var name in shelf.Saved.Keys.Where(n =>
                     !shelf.Contents.Profiles.Exists(p => p.Name.Equals(n, StringComparison.OrdinalIgnoreCase))
                 ).ToList()) {
            _folder.Delete(type, name);
            shelf.Saved.Remove(name);
        }

        if (_lastUsed.GetValueOrDefault(type.Id, DefaultName) == shelf.Contents.BaseName) return;
        var updated = new Dictionary<string, string>(_lastUsed) { [type.Id] = shelf.Contents.BaseName };
        _folder.SaveLastUsed(updated);
        _lastUsed[type.Id] = shelf.Contents.BaseName;
    }

    private void Edit(string what, Func<Contents, Contents> change) {
        if (Shown == Connected) Sync();
        var before = ShelfOf(Shown).Contents;
        var after = WithFollowers(before, change(before));
        if (after.CurrentName == before.CurrentName && after.BaseName == before.BaseName && after.Apps == before.Apps &&
            after.Profiles.SequenceEqual(before.Profiles)) return;
        Remember(before, what);
        Put(Shown, after);
        Changed?.Invoke();
    }

    // Default is what the others follow, so a change to it reaches them at once and they stay complete by themselves.
    private static Contents WithFollowers(Contents before, Contents after) {
        var (old, now) = (before.Named(DefaultName), after.Named(DefaultName));
        return old == now
            ? after
            : after with {
                Profiles = after.Profiles.ConvertAll(p =>
                    p.Follows && p.Name != DefaultName ? ProfileParts.Follow(p, old, now) : p
                )
            };
    }

    private void Remember(Contents before, string what) {
        _history.Add((before, what));
        if (_history.Count > MostUndoSteps) _history.RemoveAt(0);
    }

    private void Put(ControllerType type, Contents contents) {
        ShelfOf(type).Contents = contents;
        if (type == Connected) Apply();
    }

    private LabConfiguration InUse(Contents contents) {
        return _appInFront is null
            ? contents.Current
            : contents.Named(contents.OwnerOf(_appInFront) ?? contents.BaseName);
    }

    private Shelf ShelfOf(ControllerType type) {
        if (_shelves.TryGetValue(type, out var known)) return known;
        var loaded = _folder.LoadConfigurations(type, _problems);
        var saved = loaded.ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);
        var profiles = saved.ContainsKey(DefaultName) ? loaded : [.. loaded, BuiltIn];
        var name = _lastUsed.GetValueOrDefault(type.Id, DefaultName);

        // Earlier builds called the built-in profile "Defaults".
        if (name == "Defaults" && !saved.ContainsKey(name)) name = DefaultName;
        if (!profiles.Exists(p => p.Name == name)) {
            _problems.Add(Texts.Of("profile_library.the_profile_is_missing_so", type.Name, name, DefaultName));
            name = DefaultName;
        }

        // Default is for everything else, so it never belongs to an app.
        var apps = _apps.Of(type).RemoveRange(
            _apps.Of(type).Where(a => a.Value == DefaultName || !profiles.Exists(p => p.Name == a.Value))
                 .Select(a => a.Key)
        );
        if (apps.ContainsValue(name)) name = DefaultName;
        return _shelves[type] = new Shelf(new Contents(Sort([.. profiles]), name, name, apps), saved);
    }

    private static ImmutableList<LabConfiguration> Sort(ImmutableList<LabConfiguration> profiles) {
        return [.. profiles.OrderBy(p => p.Name != DefaultName).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)];
    }

    // Current is what the app shows. Base is used in every app without a profile of its own, and never has apps itself.
    private sealed record Contents(
        ImmutableList<LabConfiguration> Profiles,
        string CurrentName,
        string BaseName,
        ImmutableSortedDictionary<string, string> Apps
    ) {
        public LabConfiguration Current => Named(CurrentName);

        public LabConfiguration Named(string name) {
            return Profiles.Find(p => p.Name == name) ?? Profiles[0];
        }

        /// <summary>The profile for an app: its own, or else the one for its kind of app.</summary>
        public string? OwnerOf(string app) {
            return Apps.GetValueOrDefault(app) ??
                   (AppCategories.OfApp(app) is { } kind
                       ? Apps.GetValueOrDefault(kind.Id)
                       : null);
        }

        public bool HasApps(string name) {
            return Apps.ContainsValue(name);
        }

        public Contents WithChosen(string name) {
            return this with { CurrentName = name, BaseName = HasApps(name) ? BaseName : name };
        }
    }

    // Saved holds what is on disk, so only differences are written and only known files are deleted.
    private sealed class Shelf(Contents contents, Dictionary<string, LabConfiguration> saved) {
        public Contents Contents { get; set; } = contents;
        public Dictionary<string, LabConfiguration> Saved { get; } = saved;
    }
}
