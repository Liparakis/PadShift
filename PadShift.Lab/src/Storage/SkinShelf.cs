using System.Text.Json;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Storage;

/// <summary>
///     The skins to choose from: the two that come with PadShift, and the user's own. Each of those is a file in the skins
///     folder, with its picture beside it.
/// </summary>
/// <remarks>
///     UI thread only. A file that cannot be used is reported and stays as it is. The picture is a copy that was drawn
///     again, so a skin says nothing about where it came from, and what else was in the file is gone.
/// </remarks>
internal sealed class SkinShelf {
    private const int Most = 60;
    private const int LargestFile = 16 * 1024;
    private const int LargestPicture = 40 * 1024 * 1024;

    // Enough for a window that fills most displays, and about 6 MB of memory.
    private const int PictureWidth = 1600;

    private static readonly JsonSerializerOptions Readable = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly LabFolder _folder;
    private readonly List<SkinDefinition> _own = [];
    private readonly List<string> _problems;
    private readonly string _root;
    private (bool IsDark, int Accent, bool IsGlass) _usual;

    public SkinShelf(LabFolder folder, List<string> problems) {
        (_folder, _problems, _root) = (folder, problems, Path.Combine(folder.Root, "skins"));
        var (name, accent, isGlass) = folder.LoadTheme(problems);
        _usual = (name != "Light", accent ?? AccentColor.Default, isGlass ?? true);
        foreach (var path in Files()) {
            try {
                _own.Add(Read(path));
            } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) {
                problems.Add($"skins\\{Path.GetFileName(path)}: {e.Message}");
            }
        }
    }

    public IReadOnlyList<SkinDefinition> All => [BuiltIn(true), BuiltIn(false), .. _own];
    public bool HasRoom => _own.Count < Most;

    /// <summary>The skin that was in use last.</summary>
    public Theme Load() {
        var id = _folder.LoadSkin(_problems);
        if (id is not null && _own.All(s => s.Id != id))
            _problems.Add("The skin in use is missing, so the usual one is used.");
        return Theme.Of(_own.FirstOrDefault(s => s.Id == id) ?? BuiltIn(_usual.IsDark));
    }

    /// <summary>Remembers which skin is in use and how it looks now, or says why that did not work.</summary>
    public void Keep(Theme theme) {
        var skin = theme.Definition;
        try {
            if (!skin.IsOwn) {
                _usual = (skin.IsDark, skin.Accent, theme.IsGlass);
                _folder.SaveTheme(theme.Name, skin.Accent, theme.IsGlass);
                return;
            }

            var at = _own.FindIndex(s => s.Id == skin.Id);
            if (at < 0 || _own[at] != skin) {
                Write(skin);
                if (at < 0) _own.Add(skin);
                else _own[at] = skin;
            }

            if (_folder.LoadSkin(_problems) != skin.Id) _folder.SaveSkin(skin.Id);
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            _problems.Add(Texts.Of("app_window.the_theme_was_not_saved", e.Message));
        }
    }

    /// <summary>A new skin that looks like this one. It is written once it is in use.</summary>
    /// <exception cref="IOException">Its picture could not be copied.</exception>
    /// <exception cref="UnauthorizedAccessException">Its picture could not be copied.</exception>
    public SkinDefinition Copy(SkinDefinition original, string name) {
        var skin = original with {
            Id = SkinDefinition.OwnPrefix + Guid.NewGuid().ToString("N")[..12], Name = name, Picture = null
        };
        if (original.Picture is not { } picture) return skin;
        File.Copy(picture, PictureOf(skin.Id));
        return skin with { Picture = PictureOf(skin.Id) };
    }

    /// <summary>Adds a skin from someone else, and writes it.</summary>
    /// <param name="picture">Only one that <see cref="PictureShrinker" /> made.</param>
    /// <exception cref="IOException">It could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">It could not be written.</exception>
    public SkinDefinition Add(SkinDefinition skin, byte[]? picture) {
        skin = skin with { Id = SkinDefinition.OwnPrefix + Guid.NewGuid().ToString("N")[..12], Picture = null };
        try {
            if (picture is not null) {
                Directory.CreateDirectory(_root);
                File.WriteAllBytes(PictureOf(skin.Id), picture);
                skin = skin with { Picture = PictureOf(skin.Id) };
            }

            Write(skin);
        } catch {
            File.Delete(PictureOf(skin.Id));
            throw;
        }

        _own.Add(skin);
        return skin;
    }

    /// <summary>Makes a picture from outside safe to keep and to send.</summary>
    /// <exception cref="FormatException">It is no picture, or too large.</exception>
    public static byte[] Clean(byte[] picture) {
        var folder = Directory.CreateTempSubdirectory("padshift-");
        try {
            var (whole, small) = (Path.Combine(folder.FullName, "whole"), Path.Combine(folder.FullName, "small"));
            File.WriteAllBytes(whole, picture);
            PictureShrinker.Shrink(whole, small, PictureWidth);
            return File.ReadAllBytes(small);
        } finally {
            folder.Delete(true);
        }
    }

    /// <summary>Deletes one of the user's own.</summary>
    /// <exception cref="IOException">It could not be deleted.</exception>
    /// <exception cref="UnauthorizedAccessException">It could not be deleted.</exception>
    public void Remove(SkinDefinition skin) {
        File.Delete(FileOf(skin.Id));
        _own.RemoveAll(s => s.Id == skin.Id);
        File.Delete(PictureOf(skin.Id));
    }

    /// <summary>Gives one of the user's own a picture. Can run on any thread.</summary>
    /// <exception cref="FormatException">It is no picture, or too large.</exception>
    /// <exception cref="IOException">It could not be read or written.</exception>
    /// <exception cref="UnauthorizedAccessException">It could not be written.</exception>
    public SkinDefinition AddPicture(SkinDefinition skin, Stream source) {
        Directory.CreateDirectory(_root);
        var path = PictureOf(skin.Id);
        var (whole, small) = (path + ".whole.tmp", path + ".tmp");
        try {
            CopyLimited(source, whole);
            PictureShrinker.Shrink(whole, small, PictureWidth);
            File.Move(small, path, true);
        } finally {
            File.Delete(whole);
            File.Delete(small);
        }

        return skin with { Picture = path, Backdrop = Backdrop.Picture };
    }

    private static void CopyLimited(Stream source, string path) {
        using var file = File.Create(path);
        var part = new byte[64 * 1024];
        for (int length; (length = source.Read(part)) > 0;) {
            if (file.Length + length > LargestPicture)
                throw new FormatException(Texts.Of("skin.the_picture_is_too_large"));
            file.Write(part, 0, length);
        }
    }

    private SkinDefinition BuiltIn(bool isDark) => SkinDefinition.BuiltIn(isDark, _usual.Accent, _usual.IsGlass);
    private string FileOf(string id) => Path.Combine(_root, id[SkinDefinition.OwnPrefix.Length..] + ".json");
    private string PictureOf(string id) => Path.Combine(_root, id[SkinDefinition.OwnPrefix.Length..] + ".jpg");

    private void Write(SkinDefinition skin) {
        Directory.CreateDirectory(_root);
        LabFolder.WriteSafely(
            FileOf(skin.Id), JsonSerializer.Serialize(
                SkinFile.Of(skin), Readable
            )
        );
    }

    private SkinDefinition Read(string path) {
        if (new FileInfo(path).Length > LargestFile) throw new JsonException("The file is too large.");
        var file = JsonSerializer.Deserialize<SkinFile>(File.ReadAllText(path), Readable);
        var id = SkinDefinition.OwnPrefix + Path.GetFileNameWithoutExtension(path);
        var skin = file?.ToSkin(id) ?? throw new JsonException("It is empty.");
        if (File.Exists(PictureOf(id))) return skin with { Picture = PictureOf(id) };
        if (skin.Backdrop == Backdrop.Picture) _problems.Add($"The picture of the skin {skin.Name} is missing.");
        return skin;
    }

    private string[] Files() {
        try {
            return Directory.Exists(_root)
                ? [.. Directory.EnumerateFiles(_root, "*.json").Order(StringComparer.OrdinalIgnoreCase).Take(Most)]
                : [];
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            _problems.Add($"The skins folder could not be read: {e.Message}");
            return [];
        }
    }
}
