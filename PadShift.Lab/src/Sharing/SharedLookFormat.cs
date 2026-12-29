using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using PadShift.Core.Actions;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Shell;
using PadShift.Lab.Storage;
using PadShift.Lab.Studio;
using PadShift.Platform.Windows.Desktop;

namespace PadShift.Lab.Sharing;

/// <summary>Turns a front page with its skin, buttons, and designs into one file, and back.</summary>
/// <remarks>
///     The file is a zip: <c>manifest.json</c> says what it is, <c>theme.json</c> holds the page, each design has a
///     folder, and <c>preview.jpg</c> is only for looking at it elsewhere. Up to beta 13 it was one JSON without
///     designs, which can still be read.
///     A file from outside is hostile until it was read here. It can hold what PadShift itself does, key combinations,
///     and addresses of websites. There is no way to write a program or a script in it. Everything in it gets a new ID,
///     so it can never mean something that the user already has, such as one of their scripts.
/// </remarks>
internal static class SharedLookFormat {
    public const int LargestFile = 12 * 1024 * 1024;
    private const string Format = "padshift-theme";
    private const int Version = 1;
    private const string OldFormat = "padshift-look";
    private const int OldVersion = 1;
    private const string ManifestName = "manifest.json", ThemeName = "theme.json", BackgroundName = "background.jpg";
    private const int MostPlaces = 200;
    private const int MostActions = 200;
    private const int LongestAddress = 500;

    // Far more than the page, so only nonsense is refused.
    private const double Farthest = 10_000;

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, false) }
    };

    /// <param name="preview">How it looks, as a JPEG.</param>
    /// <exception cref="IOException">It is larger than a file can be.</exception>
    public static byte[] Write(SharedLook look, byte[]? preview = null) {
        var files = new List<(string, byte[])> {
            (ManifestName, Json(
                new Manifest(Format, Version, look.Name, look.Author, look.Edition, look.Id, look.Maker)
            )),
            (ThemeName, Json(
                new ThemeFile(
                    look.Origin, look.Places.ToDictionary(), SkinFile.Of(look.Skin), [.. look.Buttons],
                    [.. look.Actions.Select(a => new ActionEntry(a.Id, a.Name, a.Kind, a.Target))],
                    [.. look.Designs.Select(d => d.Design.Id)]
                )
            ))
        };
        if (preview is not null) files.Add(("preview.jpg", preview));
        if (look.Picture is { } picture) files.Add((BackgroundName, picture));
        foreach (var (at, design) in look.Designs.Index()) {
            files.Add((FolderOf(at) + DesignShelf.FileName, Encoding.UTF8.GetBytes(DesignFormat.Write(design.Design))));
            files.AddRange(design.Files.Select(f => (FolderOf(at) + f.Key, f.Value)));
        }

        var content = Package.Pack(files);
        return content.Length <= LargestFile
            ? content
            : throw new IOException(Texts.Of("look.its_pictures_are_too_large"));

        static byte[] Json<T>(T part) {
            return JsonSerializer.SerializeToUtf8Bytes(part, Options);
        }
    }

    private static string FolderOf(int design) => $"designs/{design + 1}/";

    /// <summary>Reads a file from outside. Its pictures are made again, so nothing else in them is kept.</summary>
    /// <exception cref="FormatException">It is no such file, it is damaged, or it needs a newer PadShift.</exception>
    /// <exception cref="IOException">There was no room for its picture.</exception>
    /// <exception cref="UnauthorizedAccessException">There was no room for its picture.</exception>
    public static SharedLook Read(ReadOnlySpan<byte> content) {
        if (content.Length > LargestFile) throw new FormatException(Texts.Of("share.the_file_is_too_large"));
        try {
            return Package.IsOne(content) ? ReadPackage(Package.Unpack(content)) : ReadOld(content);
        } catch (JsonException) {
            throw new FormatException(Texts.Of("look.this_file_is_damaged"));
        }
    }

    private static SharedLook ReadOld(ReadOnlySpan<byte> content) {
        if (content.StartsWith("\uFEFF"u8)) content = content[3..];
        var file = JsonSerializer.Deserialize<LookFile>(content, Options);
        Check(file?.Format == OldFormat, file?.Version == OldVersion, file?.Page);
        return Read(file!);
    }

    private static SharedLook ReadPackage(Dictionary<string, byte[]> files) {
        var manifest = files.TryGetValue(ManifestName, out var first)
            ? JsonSerializer.Deserialize<Manifest>(first, Options)
            : null;
        Check(manifest?.Format == Format, manifest?.Version == Version, Layout.Blank.Id);
        if (!files.TryGetValue(ThemeName, out var second) ||
            JsonSerializer.Deserialize<ThemeFile>(second, Options) is not { } theme) throw new JsonException();
        Check(true, true, theme.Page);
        if (manifest is not { Edition: >= 1 and <= SharedLook.MostEditions } ||
            (manifest.Author is { } author && !OwnButton.IsName(author)) ||
            (manifest.Maker is { } maker && !OwnButton.IsName(maker)) ||
            (manifest.Id is { } id && !SharedLook.IsId(id)) ||
            theme.Designs is { Count: > SharedDesign.Most }) throw new JsonException();
        return Read(
            new LookFile(
                Format, Version, manifest.Name, theme.Page, theme.Places, theme.Skin,
                files.GetValueOrDefault(BackgroundName), theme.Buttons, theme.Actions
            ) { Designs = [.. (theme.Designs ?? []).Select(ReadDesign)] }
        ) with { Author = manifest.Author, Edition = manifest.Edition, Id = manifest.Id, Maker = manifest.Maker };

        DesignEntry ReadDesign(string? id, int at) {
            var folder = FolderOf(at);
            return new DesignEntry(
                id, files.TryGetValue(folder + DesignShelf.FileName, out var text)
                    ? Encoding.UTF8.GetString(text)
                    : null,
                files.Where(f => f.Key.StartsWith(folder, StringComparison.Ordinal))
                     .Select(f => (Name: f.Key[folder.Length..], f.Value)).Where(f => f.Name != DesignShelf.FileName)
                     .ToDictionary(f => f.Name, f => f.Value)
            );
        }
    }

    private static void Check(bool isOne, bool isKnown, string? page) {
        if (!isOne) throw new FormatException(Texts.Of("look.this_is_no_front_page"));
        if (!isKnown || Layout.Origin(page) is null)
            throw new FormatException(Texts.Of("look.this_needs_a_newer_padshift"));
    }

    /// <summary>Whether an action can be in a shared file.</summary>
    /// <param name="find">Finds the actions that it holds.</param>
    public static bool CanTravel(CustomAction action, Func<string, CustomAction?> find) {
        return action.Kind switch {
            ActionKind.Keys => KeyNames.Parse(action.Target) is not null,
            ActionKind.Open => AddressOf(action.Target) is not null,
            ActionKind.Sequence or ActionKind.Wheel => action.Parts?.All(p =>
                !CustomAction.IsId(p) ||
                (find(p) is { } part && part.Level < action.Level && CanTravel(part, find))
            ) == true,
            _ => false
        };
    }

    /// <summary>The address of a website, written so that it cannot look like another one, or null for anything
    /// else.</summary>
    private static string? AddressOf(string text) {
        if (text.Length > LongestAddress || !Uri.TryCreate(text, UriKind.Absolute, out var address) ||
            address.Scheme is not ("https" or "http") || address.UserInfo.Length > 0 || address.IdnHost.Length == 0)
            return null;
        var plain = new UriBuilder(address) { Host = address.IdnHost }.Uri.AbsoluteUri;
        return plain.All(char.IsAscii) ? plain : null;
    }

    private static SharedLook Read(LookFile file) {
        if (file.Name is not { } name || !OwnButton.IsName(name) || file.Skin is null ||
            file.Places is not { Count: <= MostPlaces } places ||
                file.Buttons is not { Count: <= OwnButton.Most } buttons ||
            file.Actions is not { Count: <= MostActions } actions ||
                file.Designs is { Count: > SharedDesign.Most } || buttons.Any(b => b?.IsValid() != true) ||
            buttons.Any(b => !BuiltInActions.IsActionId(b.Action)) ||
            buttons.DistinctBy(b => b.Id).Count() < buttons.Count) throw new JsonException();

        var known = ReadActions(actions);
        var buttonIds = buttons.ToDictionary(b => b.Id, _ => OwnButton.NewId());
        // One that is not in the file gets an ID that nothing has, and not the one it came with.
        var ready = buttons.Select(b => b with {
                Id = buttonIds[b.Id], Action = NewIdOf(b.Action)
            }
        ).ToList();
        var designs = ReadDesigns(file, NewIdOf);
        var used = ready.Select(b => b.Action).Concat(designs.Values.SelectMany(d => d.Actions)).ToHashSet();
        foreach (var holder in known.Values.OrderByDescending(a => a.Level).Where(a => used.Contains(a.Id)))
            used.UnionWith(holder.Parts!);

        var here = new Dictionary<string, Place>();
        foreach (var (id, place) in places) {
            if (!IsNear(place.X) ||
                !IsNear(place.Y) || !IsNear(place.Scale) || id.Length > 64) throw new JsonException();
            if (buttonIds.TryGetValue(id, out var button)) here[button] = place;
            else if (designs.TryGetValue(id, out var design)) here[design.Design.Id] = place;
            else if (id.StartsWith(Block.Prefix, StringComparison.Ordinal)) here[id] = place;
        }

        var skin = file.Skin.ToSkin("");
        var picture = skin.Backdrop == Backdrop.Picture && file.Picture is { } bytes ? SkinShelf.Clean(bytes) : null;
        if (skin.Backdrop == Backdrop.Picture && picture is null) skin = skin with { Backdrop = Backdrop.None };
        return new SharedLook(
            name, Layout.Origin(file.Page)!.Id, Layout.PlacesFrom(file.Page, here), skin, ready, [.. known.Values.Where(a => used.Contains(a.Id))], picture
        ) { Designs = [.. designs.Values] };

        string NewIdOf(string action) {
            return !CustomAction.IsId(action) ? action : known.GetValueOrDefault(action)?.Id ?? CustomAction.NewId();
        }

        static bool IsNear(double value) {
            return Math.Abs(value) <= Farthest;
        }
    }

    // By the ID they came with. Only an empty page has a design for the page itself, and never more than one.
    private static Dictionary<string, SharedDesign> ReadDesigns(LookFile file, Func<string, string> rename) {
        var read = new Dictionary<string, SharedDesign>();
        foreach (var entry in file.Designs ?? []) {
            if (entry is not { Id: { } id, Design: { } text, Files: { } files }) throw new JsonException();
            if (!read.TryAdd(id, SharedDesign.Read(text, files, rename))) throw new JsonException();
        }

        if (read.Values.Count(d =>
            d.Design.IsPage) > (Layout.Origin(file.Page)!.IsBlank ? 1 : 0)) throw new JsonException();
        return read;
    }

    // By the ID they came with, each with a new one.
    private static Dictionary<string, CustomAction> ReadActions(List<ActionEntry> entries) {
        // Also as they came, since what holds others names them by the IDs they had.
        var (came, read) = (new Dictionary<string, CustomAction>(), new Dictionary<string, CustomAction>());
        // Those that hold others last, since they name them.
        foreach (var entry in entries.OrderBy(e => e is null ? 0 : new CustomAction("", "", e.Kind, "").Level)) {
            if (entry is not { Id: { } id, Name: { } name, Target: { } target } || !CustomAction.IsId(id) ||
                !OwnButton.IsName(name)) throw new JsonException();
            var action = new CustomAction(CustomAction.NewId(), name, entry.Kind, target);
            if (!came.TryAdd(id, action) || !CanTravel(action, came.GetValueOrDefault)) throw new JsonException();
            read[id] = action.Kind == ActionKind.Open
                ? action with { Target = AddressOf(target)! }
                : Renamed(action, read);
        }

        return read;
    }

    /// <summary>The same, with the IDs that what it holds has now.</summary>
    public static CustomAction Renamed(CustomAction action, IReadOnlyDictionary<string, CustomAction> now) {
        return action.WithParts(p => now.TryGetValue(p, out var part) ? part.Id : p);
    }

    private sealed record ActionEntry(string? Id, string? Name, ActionKind Kind, string? Target);

    /// <summary>What was in one JSON before there were packages. A package is put together to one of these.</summary>
    private sealed record LookFile(
        string? Format,
        int Version,
        string? Name,
        string? Page,
        Dictionary<string, Place>? Places,
        SkinFile? Skin,
        byte[]? Picture,
        List<OwnButton>? Buttons,
        List<ActionEntry>? Actions
    ) {
        [JsonIgnore]
        public List<DesignEntry>? Designs { get; init; }
    }

    /// <param name="Author">What the one who made it wants to be called, if anything.</param>
    /// <param name="Edition">Counts up each time the page is saved to a file.</param>
    /// <param name="Id">The same in every edition. Not in beta 14, which reads the file without it.</param>
    /// <param name="Maker">Who made the page it was made from, if anyone. Not in beta 14 either.</param>
    private sealed record Manifest(
        string? Format,
        int Version,
        string? Name,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? Author,
        int Edition,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? Id = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? Maker = null
    );

    /// <param name="Designs">The IDs of its designs, in the order of their folders.</param>
    private sealed record ThemeFile(
        string? Page,
        Dictionary<string, Place>? Places,
        SkinFile? Skin,
        List<OwnButton>? Buttons,
        List<ActionEntry>? Actions,
        List<string?>? Designs
    );

    private sealed record DesignEntry(string? Id, string? Design, Dictionary<string, byte[]>? Files);
}
