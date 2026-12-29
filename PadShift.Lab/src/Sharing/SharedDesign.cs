using System.Text.Json;
using PadShift.Core.Actions;
using PadShift.Lab.Studio;

namespace PadShift.Lab.Sharing;

/// <summary>Something the user drew, with its pictures, on its way to someone else or from them.</summary>
/// <param name="Files">Its pictures and sounds by name. Fonts stay, since they belong to someone and few are free to
/// pass
/// on.</param>
internal sealed record SharedDesign(Design Design, IReadOnlyDictionary<string, byte[]> Files) {
    public const int Most = 30;
    private const int MostFiles = 100;

    /// <summary>The actions of its pieces.</summary>
    public IEnumerable<string> Actions => Design.Elements.Select(e => e.Action).OfType<string>();

    /// <summary>The IDs of the scripts whose output it shows.</summary>
    public IEnumerable<string> Scripts =>
        Design.Elements.Where(e => e.Text is not null).SelectMany(e => new LiveText(e.Text!).Scripts);

    /// <exception cref="IOException">A picture could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">A picture could not be read.</exception>
    public static SharedDesign Collect(Design design) {
        return new SharedDesign(
            design with { Elements = [.. design.Elements.Select(WithoutLocal)] },
            DesignShelf.UsedFiles(design).Where(f => !DesignFonts.IsFile(f)).ToDictionary(
                f => f, f => File.ReadAllBytes(design.PathOf(f)!)
            )
        );
    }

    /// <summary>
    ///     Reads one from outside. Each picture and sound is made again under a new name, so nothing else in its file
    ///     is kept,
    ///     and
    ///     the design gets a new ID.
    /// </summary>
    /// <param name="rename">Gives an action the ID that it has here.</param>
    /// <exception cref="JsonException">It is damaged, or holds something impossible.</exception>
    /// <exception cref="FormatException">A picture in it is none, or too large.</exception>
    public static SharedDesign Read(
        string text, IReadOnlyDictionary<string, byte[]> files, Func<string, string> rename
    ) {
        if (files.Count > MostFiles || files.Keys.Any(f => !Design.IsFileName(f))) throw new JsonException();
        var id = Design.Prefix + Guid.NewGuid().ToString("N")[..12];
        var design = DesignFormat.Read(text, id, "");
        if (design.Elements.Any(e =>
            e.Action is not null && !BuiltInActions.IsActionId(e.Action))) throw new JsonException();
        var (names, clean) = (new Dictionary<string, string>(), new Dictionary<string, byte[]>());
        var folder = Directory.CreateTempSubdirectory("padshift-");
        try {
            var here = design with { Folder = folder.FullName };
            foreach (var file in design.Elements.Select(e => e.File).OfType<string>().Distinct()) {
                if (!files.TryGetValue(file, out var content)) continue;
                using var source = new MemoryStream(content);
                var name = names[file] = DesignShelf.AddPicture(here, source);
                clean[name] = File.ReadAllBytes(Path.Combine(folder.FullName, name));
            }

            foreach (var file in design.Elements.Select(e => e.Sound).OfType<string>().Distinct()) {
                if (DesignSounds.IsOwn(file) || !files.TryGetValue(file, out var content)) continue;
                var name = names[file] = DesignSounds.Add(here, new MemoryStream(content));
                clean[name] = File.ReadAllBytes(Path.Combine(folder.FullName, name));
            }
        } finally {
            folder.Delete(true);
        }

        return new SharedDesign(
            design with {
                Elements = [
                    .. design.Elements.Select(WithoutLocal).Select(e => e with {
                            File = e.File is { } file ? names.GetValueOrDefault(file) : null,
                            Sound = e.Sound is { } sound && !DesignSounds.IsOwn(sound)
                                ? names.GetValueOrDefault(sound)
                                : e.Sound,
                            Action = e.Action is { } action ? rename(action) : null
                        }
                    )
                ]
            }, clean
        );
    }

    /// <summary>Writes its pictures to a folder, and returns the design as it is there.</summary>
    /// <exception cref="IOException">They could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">They could not be written.</exception>
    public Design Unpack(string folder) {
        Directory.CreateDirectory(folder);
        foreach (var (name, content) in Files) File.WriteAllBytes(Path.Combine(folder, name), content);
        return Design with { Folder = folder };
    }

    // A script and a font file mean nothing on another computer.
    private static Element WithoutLocal(Element element) {
        return element with {
            Font = element.Font is { } font && DesignFonts.IsFile(font) ? null : element.Font,
            Text = element.Text is { } text ? new LiveText(text).WithoutScripts() : null
        };
    }
}
