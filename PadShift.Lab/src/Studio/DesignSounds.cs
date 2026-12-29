using PadShift.Lab.Storage;

namespace PadShift.Lab.Studio;

/// <summary>Plays the sounds of designs: a few that PadShift makes itself, and files that lie beside a
/// design.</summary>
/// <remarks>UI thread only. A file is read once until it changes.</remarks>
internal sealed class DesignSounds(LabFolder folder, List<string> problems) {
    private const int MostKept = 20;

    // Faster than this it is only noise, such as when a selection is moved along a row.
    private const int Pause = 60;

    private static readonly Dictionary<string, Func<byte[]>> Made = new() {
        ["click"] = () => SoundFile.Make(0.03, t => Math.Sin(2 * Math.PI * 1800 * t) * Math.Exp(-t * 180) * 0.4),
        ["pop"] = () => SoundFile.Make(
            0.09, t => Math.Sin(2 * Math.PI * (420 * t + 2600 * t * t)) * Math.Exp(-t * 35) * 0.45
        ),
        ["chime"] = () => SoundFile.Make(
            0.6, t => (Math.Sin(2 * Math.PI * 880 * t) + 0.5 * Math.Sin(2 * Math.PI * 1318.5 * t)) * Math.Exp(-t * 7) *
                0.25
        ),
        ["low"] = () => SoundFile.Make(0.18, t => Math.Sin(2 * Math.PI * 150 * t) * Math.Exp(-t * 18) * 0.5)
    };

    private readonly Dictionary<(string Path, DateTime Changed), byte[]?> _kept = [];
    private long _last;

    /// <summary>The names of those that PadShift makes itself. They are saved, so they must never change.</summary>
    public static IReadOnlyList<string> Own { get; } = ["click", "pop", "chime", "low"];

    /// <summary>What plays a WAV file. Without one nothing is heard, as in tests.</summary>
    public Action<byte[]>? Player { private get; set; }

    /// <summary>In percent. Nothing is played at 0.</summary>
    public int Volume {
        get;
        set {
            field = value;
            folder.KeepSounds(value, problems);
        }
    } = folder.LoadSounds(problems);

    public static bool IsOwn(string name) {
        return Own.Contains(name);
    }

    public void Play(string name, Design design) {
        var now = Environment.TickCount64;
        if (Player is null || Volume <= 0 || now - _last < Pause || Find(name, design) is not { } sound) return;
        _last = now;
        Player(Volume >= 100 ? sound : SoundFile.Quieter(sound, Volume));
    }

    /// <summary>Puts a copy of a sound beside a design. Can run on any thread.</summary>
    /// <returns>Its name there.</returns>
    /// <exception cref="FormatException">It is no sound that can be read, or too long.</exception>
    /// <exception cref="IOException">It could not be read or written.</exception>
    /// <exception cref="UnauthorizedAccessException">It could not be written.</exception>
    public static string Add(Design design, Stream source) {
        var content = new MemoryStream();
        var part = new byte[64 * 1024];
        for (int length; content.Length <= SoundFile.LargestFile && (length = source.Read(part)) > 0;)
            content.Write(part, 0, length);
        var clean = SoundFile.Clean(content.GetBuffer().AsSpan(0, (int) content.Length));
        Directory.CreateDirectory(design.Folder);
        var name = $"sound-{Guid.NewGuid().ToString("N")[..8]}{SoundFile.Ending}";
        File.WriteAllBytes(Path.Combine(design.Folder, name), clean);
        return name;
    }

    // Null when it cannot be played.
    private byte[]? Find(string name, Design design) {
        var isOwn = IsOwn(name);
        if (!isOwn && design.PathOf(name) is null) return null;
        try {
            var path = isOwn ? name : design.PathOf(name)!;
            var key = (path, isOwn ? default : File.GetLastWriteTimeUtc(path));
            if (_kept.TryGetValue(key, out var kept)) return kept;
            if (_kept.Count >= MostKept) _kept.Clear();
            return _kept[key] = isOwn ? Made[name]() : Read(path);
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            return null;
        }
    }

    // It can have been put there by hand, so it is checked like any other.
    private static byte[]? Read(string path) {
        if (new FileInfo(path).Length > SoundFile.LargestFile) return null;
        try {
            return SoundFile.Clean(File.ReadAllBytes(path));
        } catch (FormatException) {
            return null;
        }
    }
}
