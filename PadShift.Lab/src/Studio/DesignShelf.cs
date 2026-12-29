using System.Text.Json;
using Avalonia.Threading;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Storage;

namespace PadShift.Lab.Studio;

/// <summary>What the user drew. Each is a folder in <c>designs</c> with a <c>design.json</c> and its pictures and
/// fonts.</summary>
/// <remarks>
///     UI thread only. The files can be edited while PadShift runs: a change shows a moment after it is saved. While a
///     file cannot be read, the design stays as it was last, and the file is never replaced.
/// </remarks>
internal sealed class DesignShelf : IDisposable {
    public const string FileName = "design.json";
    private const int LargestFile = 1024 * 1024;
    private const long LargestPicture = 40 * 1024 * 1024;
    private const int LargestAnimation = 8 * 1024 * 1024;

    // A picture in a design is seldom shown larger, and nobody sees the difference when it is.
    private const int PictureWidth = 1600;

    // Editors save in several steps.
    private static readonly TimeSpan Settled = TimeSpan.FromMilliseconds(250);

    private readonly List<string> _problems;
    private readonly string _root;

    // What is in each file as far as this knows, by the ID of its design.
    private readonly Dictionary<string, string> _texts = [];
    private readonly List<Design> _all = [];

    // The files with a mistake in them, as they were when that was said.
    private readonly Dictionary<string, string> _broken = [];
    private readonly DispatcherTimer _timer;
    private FileSystemWatcher? _watcher;

    public DesignShelf(string root, List<string> problems) {
        (_root, _problems) = (Path.Combine(root, "designs"), problems);
        _timer = new DispatcherTimer { Interval = Settled };
        _timer.Tick += (_, _) => {
            _timer.Stop();
            Reload();
        };
        Look();
        Watch();
    }

    public IReadOnlyList<Design> All => _all;
    public bool HasRoom => _all.Count < Design.Most;

    /// <summary>A file was changed from outside.</summary>
    public event Action? Changed;

    public Design? Find(string id) {
        return _all.FirstOrDefault(d => d.Id == id);
    }

    /// <summary>What is drawn on an empty page, which has the same ID apart from its beginning.</summary>
    public Design OfPage(Layout page) {
        var id = PageId(page);
        return Find(id) ?? new Design(
            id, page.Name(), DeskLayout.Sheet.Width, DeskLayout.Sheet.Height, [], FolderOf(id)
        )
            { IsPage = true };
    }

    public static string PageId(Layout page) {
        return Design.Prefix + page.Id[(page.Id.LastIndexOf('/') + 1)..];
    }

    public string FolderOf(string id) {
        return Path.Combine(_root, id[Design.Prefix.Length..]);
    }

    /// <summary>An empty one that is not kept yet.</summary>
    public Design New(string name, double width, double height) {
        var id = Design.Prefix + Guid.NewGuid().ToString("N")[..12];
        return new Design(id, name, width, height, [], FolderOf(id));
    }

    /// <summary>Adds a design, or writes what was changed about it.</summary>
    /// <exception cref="IOException">It could not be written, or its file has a mistake that must not get
    /// lost.</exception>
    /// <exception cref="UnauthorizedAccessException">It could not be written.</exception>
    public void Keep(Design design) {
        var (path, text) = (Path.Combine(design.Folder, FileName), DesignFormat.Write(design));
        var known = _texts.GetValueOrDefault(design.Id);
        if (known is not null && File.Exists(path) && File.ReadAllText(path) != known)
            throw new IOException(Texts.Of("design.its_file_was_changed"));
        Directory.CreateDirectory(design.Folder);
        LabFolder.WriteSafely(path, text);
        _texts[design.Id] = text;
        var at = _all.FindIndex(d => d.Id == design.Id);
        if (at < 0) _all.Add(design);
        else _all[at] = design;
        Watch();
    }

    /// <summary>The same under another ID, with copies of its files.</summary>
    /// <exception cref="IOException">It could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">It could not be written.</exception>
    public Design Copy(Design design, string id, string name) {
        var copy = design with { Id = id, Name = name, Folder = FolderOf(id) };
        Directory.CreateDirectory(copy.Folder);
        foreach (var file in UsedFiles(design)) File.Copy(design.PathOf(file)!, Path.Combine(copy.Folder, file), true);
        Keep(copy);
        return copy;
    }

    /// <summary>The names of the pictures, fonts, and sounds that are used and there.</summary>
    public static IReadOnlyList<string> UsedFiles(Design design) {
        return [.. design.Elements.SelectMany(e => new[] { e.File, e.Font, e.Sound }).OfType<string>().Distinct().Where(
            f => design.PathOf(f) is not null
        )];
    }

    /// <summary>Deletes a design with its folder.</summary>
    /// <exception cref="IOException">It could not be deleted.</exception>
    /// <exception cref="UnauthorizedAccessException">It could not be deleted.</exception>
    public void Remove(Design design) {
        if (Directory.Exists(design.Folder)) Directory.Delete(design.Folder, true);
        _texts.Remove(design.Id);
        _all.RemoveAll(d => d.Id == design.Id);
    }

    /// <summary>Puts a copy of a picture beside a design. Can run on any thread.</summary>
    /// <returns>Its name there.</returns>
    /// <exception cref="FormatException">It is no picture, or too large.</exception>
    /// <exception cref="IOException">It could not be read or written.</exception>
    /// <exception cref="UnauthorizedAccessException">It could not be written.</exception>
    public static string AddPicture(Design design, Stream source) {
        Directory.CreateDirectory(design.Folder);
        var stem = "picture-" + Guid.NewGuid().ToString("N")[..8];
        var whole = Path.Combine(design.Folder, stem + ".tmp");
        var small = Path.Combine(design.Folder, stem + ".small.tmp");
        try {
            using (var file = File.Create(whole)) {
                var part = new byte[64 * 1024];
                for (int length; (length = source.Read(part)) > 0;) {
                    if (file.Length + length > LargestPicture)
                        throw new FormatException(Texts.Of("skin.the_picture_is_too_large"));
                    file.Write(part, 0, length);
                }
            }

            var isMoving = new FileInfo(whole).Length <= LargestAnimation && Animation.CanPlay(whole);
            var ending = isMoving
                ? ".gif" : PictureShrinker.Shrink(whole, small, PictureWidth, true) ? ".webp"
                : ".jpg";
            var name = stem + ending;
            File.Move(isMoving ? whole : small, Path.Combine(design.Folder, name));
            return name;
        } finally {
            File.Delete(whole);
            File.Delete(small);
        }
    }

    public void Dispose() {
        _timer.Stop();
        _watcher?.Dispose();
    }

    /// <summary>Reads what was changed from outside.</summary>
    public void Reload() {
        if (Look()) Changed?.Invoke();
    }

    // Returns whether anything is different now.
    private bool Look() {
        try {
            if (!Directory.Exists(_root)) return false;
            var isChanged = false;
            var ids = new HashSet<string>();
            foreach (
                var folder in Directory.EnumerateDirectories(_root).Order(StringComparer.OrdinalIgnoreCase).Take(Design.Most)
            ) {
                if (!File.Exists(Path.Combine(folder, FileName))) continue;
                var id = Design.Prefix + Path.GetFileName(folder);
                ids.Add(id);
                isChanged |= Read(id, folder);
            }

            var gone = _all.RemoveAll(d => !ids.Contains(d.Id));
            foreach (var id in _texts.Keys.Except(ids).ToList()) _texts.Remove(id);
            foreach (var id in _broken.Keys.Except(ids).ToList()) _broken.Remove(id);
            return isChanged || gone > 0;
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            _problems.Add(Texts.Of("design.the_folder_was_not_read", e.Message));
            return false;
        }
    }

    private bool Read(string id, string folder) {
        var text = "";
        try {
            var path = Path.Combine(folder, FileName);
            if (id.Length > 64) throw new JsonException(Texts.Of("design.its_name_size_or_ids"));
            if (new FileInfo(path).Length > LargestFile) throw new JsonException(
                Texts.Of("share.the_file_is_too_large")
            );
            text = File.ReadAllText(path);
            if (_texts.GetValueOrDefault(id) == text) return false;
            var design = DesignFormat.Read(text, id, folder);
            // Only now, so nothing is written over a file with a mistake in it.
            _texts[id] = text;
            _broken.Remove(id);
            var at = _all.FindIndex(d => d.Id == id);
            if (at < 0) _all.Add(design);
            else _all[at] = design;
            return true;
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) {
            // Said once, and not again whenever something else changes.
            if (_broken.TryGetValue(id, out var said) && said == text) return false;
            _broken[id] = text;
            _problems.Add(Texts.Of("design.this_was_not_used", Find(id)?.Name ?? Path.GetFileName(folder), Mistake(e)));
            return true;
        }
    }

    // Those of the reader itself are long, and only the line helps.
    private static string Mistake(Exception e) {
        return e is JsonException { LineNumber: { } line } ? Texts.Of("design.look_at_line", line + 1) : e.Message;
    }

    // The folder is only made once there is a design, so there may be nothing to watch before that.
    private void Watch() {
        if (_watcher is not null || !Directory.Exists(_root)) return;
        try {
            _watcher = new FileSystemWatcher(_root) {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.DirectoryName
            };
            _watcher.Changed += Notice;
            _watcher.Created += Notice;
            _watcher.Renamed += Notice;
            _watcher.Deleted += Notice;
            _watcher.EnableRaisingEvents = true;
        } catch (Exception e) when (e is IOException or ArgumentException) {
            _problems.Add(Texts.Of("design.the_folder_was_not_read", e.Message));
        }

        // On a thread of its own.
        void Notice(object sender, FileSystemEventArgs e) {
            Dispatcher.UIThread.Post(() => {
                    _timer.Stop();
                    _timer.Start();
                }
            );
        }
    }
}
