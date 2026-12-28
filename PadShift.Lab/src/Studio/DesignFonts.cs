using Avalonia.Media;
using Avalonia.Media.Fonts;

namespace PadShift.Lab.Studio;

/// <summary>Fonts for designs: those of this computer, and files that lie beside a design.</summary>
/// <remarks>UI thread only. A file is read once. One that cannot be used gives the usual font.</remarks>
internal sealed class DesignFonts {
    private const long LargestFile = 12 * 1024 * 1024;
    private const int MostFiles = 40;
    private static readonly Uri Key = new("fonts:padshift-designs");
    private readonly Files _files = new();
    private readonly Dictionary<string, FontFamily?> _read = [];
    private bool _isAdded;

    public static bool IsFile(string name) {
        return name.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase) || name.EndsWith(
            ".otf", StringComparison.OrdinalIgnoreCase
        );
    }

    /// <summary>The font files beside a design.</summary>
    public static IReadOnlyList<string> Beside(Design design) {
        try {
            return Directory.Exists(design.Folder)
                ? [.. Directory.EnumerateFiles(design.Folder).Select(f =>
                    Path.GetFileName(f)).Where(f => IsFile(f) && Design.IsFileName(f)).Order().Take(MostFiles)]
                : [];
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            return [];
        }
    }

    /// <returns>Null for the usual font.</returns>
    public FontFamily? Of(string? name, Design design) {
        if (name is null) return null;
        if (!IsFile(name)) return FontFamily.Parse(name);
        if (design.PathOf(name) is not { } path) return null;
        if (_read.TryGetValue(path, out var known)) return known;
        return _read[path] = _read.Count < MostFiles ? Read(path) : null;
    }

    private FontFamily? Read(string path) {
        try {
            if (new FileInfo(path).Length > LargestFile) return null;
            if (!_isAdded) FontManager.Current.AddFontCollection(_files);
            _isAdded = true;
            // The collection reads from it later too, so it must stay.
            return _files.TryAddGlyphTypeface(new MemoryStream(File.ReadAllBytes(path)), out var face) &&
                face is not null
                ? new FontFamily($"{Key}#{face.FamilyName}")
                : null;
        } catch (Exception e) when (
            e is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException
        ) {
            return null;
        }
    }

    private sealed class Files : FontCollectionBase {
        public override Uri Key => DesignFonts.Key;
    }
}
