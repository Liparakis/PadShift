using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;

namespace PadShift.Platform.Windows.Speech;

/// <param name="Folder">Inside the folder of all models.</param>
/// <param name="Sha256">Of exactly this file. Anything else is thrown away.</param>
internal sealed record ModelFile(string Folder, string Name, string Address, long Size, string Sha256);

/// <param name="Progress">In percent while downloading.</param>
public sealed record ModelState(bool IsReady, int? Progress, bool HasFailed);

/// <summary>The speech models and the voice program on this computer, which are not part of PadShift's own download. Nothing is downloaded until the user asks for it, and nothing is ever sent.</summary>
/// <remarks>Safe from any thread. One download at a time. <see cref="Changed"/> is raised on a background thread.</remarks>
public sealed class VoiceModels : IDisposable
{
    private const string ProgramName = "PadShift.Platform.Windows.Voice.exe";
    private const string Parakeet = "https://huggingface.co/csukuangfj/sherpa-onnx-nemo-parakeet-tdt-0.6b-v3-int8/resolve/1b9656b62082e659d631466eedad15e7fa75b2e0/";
    private const string Whisper = "https://huggingface.co/ggerganov/whisper.cpp/resolve/5359861c739e955e79d9a303bcbc70fb988958b1/";

    private static readonly Dictionary<string, ModelFile[]> Files = new()
    {
        ["en"] =
        [
            new("parakeet", "encoder.int8.onnx", Parakeet, 653312901, "75746d7d8c3c386eb12e4a853f97bc821c577f2635aba078777ed3466c5dfd2f"),
            new("parakeet", "decoder.int8.onnx", Parakeet, 11845274, "0222a86147299d4dee90edf95b6d13827edb42ad8b7c9cf0b2582f030937c0b5"),
            new("parakeet", "joiner.int8.onnx", Parakeet, 6355277, "cbd02f3696e9944970111fb439d9c3fd365a80374565f13f2b9c7007d253fc98"),
            new("parakeet", "tokens.txt", Parakeet, 93939, "d58544679ea4bc6ac563d1f545eb7d474bd6cfa467f0a6e2c1dc1c7d37e3c35d"),
        ],
        ["el"] = [new("whisper", "ggml-large-v3-turbo-q5_0.bin", Whisper, 574041195, "394221709cd5ad1f40c46e6031ca61bce88931e6e088c188294c6d5a55ffa7e2")],
    };

    private readonly Func<ModelFile, CancellationToken, Task<Stream>> _open;
    private readonly IReadOnlyDictionary<string, ModelFile[]> _files;
    private readonly ModelFile? _archive;
    private readonly Lock _gate = new();
    private volatile HashSet<string> _ready;
    // Guarded by _gate.
    private CancellationTokenSource? _download;
    private (string Language, int Progress)? _current;
    private string? _failed;

    /// <param name="folder">Made when it is needed.</param>
    /// <param name="besideApp">Where the voice program is when PadShift was built here, in which case it is not downloaded.</param>
    public VoiceModels(string folder, string besideApp) : this(folder, Files, OpenOnline, ArchiveOfThisVersion(), besideApp)
    {
    }

    internal VoiceModels(string folder, IReadOnlyDictionary<string, ModelFile[]> files, Func<ModelFile, CancellationToken, Task<Stream>> open, ModelFile? archive, string besideApp)
    {
        (Folder, _files, _open) = (folder, files, open);
        if (File.Exists(Path.Combine(besideApp, ProgramName))) Program = Path.Combine(besideApp, ProgramName);
        else if ((_archive = archive) is not null) Program = Path.Combine(ProgramFolder, ProgramName);
        _ready = FindReady();
    }

    /// <summary>Where installed copies of PadShift keep the voice program and the models.</summary>
    public static string UsualFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PadShift Voice");

    public event Action? Changed;

    public string Folder { get; }

    /// <summary>The voice program, which may still have to be downloaded, or null when this version of PadShift has none.</summary>
    public string? Program { get; }

    // By fingerprint, so another version of PadShift never starts a program that it does not know.
    private string ProgramFolder => Path.Combine(Folder, "program", _archive!.Sha256[..16]);

    public ModelState StateOf(string language)
    {
        lock (_gate) return new(IsReady(language), _current?.Language == language ? _current.Value.Progress : null, _failed == language);
    }

    /// <summary>Whether everything for a language is here. It was looked up before, so this never reads the disk.</summary>
    public bool IsReady(string language) => _ready.Contains(language);

    /// <summary>In megabytes, of what is not here yet.</summary>
    public int SizeOf(string language) => (int)(Missing(language).Sum(f => f.Size) / 1_000_000);

    /// <summary>Starts a download, unless one is going on.</summary>
    public void Download(string language) => _ = DownloadAsync(language);

    internal async Task DownloadAsync(string language)
    {
        CancellationTokenSource stop;
        lock (_gate)
        {
            if (_download is not null) return;
            (_download, _current, _failed) = (stop = new CancellationTokenSource(), (language, 0), null);
        }

        Changed?.Invoke();
        var isComplete = false;
        try
        {
            await Task.Run(() => Fetch(language, stop.Token)).ConfigureAwait(false);
            isComplete = true;
        }
        catch (Exception e) when (e is IOException or HttpRequestException or InvalidDataException or UnauthorizedAccessException or OperationCanceledException)
        {
            // Said on screen. The next try starts again with the file that is missing.
        }

        _ready = FindReady();
        lock (_gate)
        {
            (_download, _current) = (null, null);
            if (!isComplete && !stop.IsCancellationRequested) _failed = language;
            stop.Dispose();
        }

        Changed?.Invoke();
    }

    public void Stop()
    {
        lock (_gate) _download?.Cancel();
    }

    /// <summary>Deletes the files of a language.</summary>
    /// <exception cref="IOException">They are in use.</exception>
    public void Remove(string language)
    {
        try
        {
            foreach (var file in _files[language]) File.Delete(PathOf(file));
        }
        finally
        {
            _ready = FindReady();
            Changed?.Invoke();
        }
    }

    public void Dispose() => Stop();

    private string PathOf(ModelFile file) => Path.Combine(Folder, file.Folder, file.Name);

    private async Task Fetch(string language, CancellationToken stop)
    {
        var files = Missing(language);
        var (total, received) = (files.Sum(f => f.Size), 0L);
        foreach (var file in files)
        {
            var path = PathOf(file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var unfinished = path + ".part";
            try
            {
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                await using (var source = await _open(file, stop).ConfigureAwait(false))
                await using (var target = File.Create(unfinished))
                {
                    var buffer = new byte[1 << 17];
                    var size = 0L;
                    for (int read; (read = await source.ReadAsync(buffer, stop).ConfigureAwait(false)) > 0;)
                    {
                        if ((size += read) > file.Size) throw new InvalidDataException("The file is larger than it should be.");
                        hash.AppendData(buffer, 0, read);
                        await target.WriteAsync(buffer.AsMemory(0, read), stop).ConfigureAwait(false);
                        Report(language, (int)((received + size) * 100 / total));
                    }
                }

                if (Convert.ToHexStringLower(hash.GetHashAndReset()) != file.Sha256) throw new InvalidDataException("This is not the expected file.");
                File.Move(unfinished, path, overwrite: true);
                received += file.Size;
                if (file == _archive) Unpack(path);
            }
            finally
            {
                File.Delete(unfinished);
            }
        }
    }

    private bool HasProgram => Program is not null && File.Exists(Program);

    // By name and size only, since checking half a gigabyte takes seconds. The fingerprint was checked when it arrived.
    private bool IsHere(ModelFile file) => new FileInfo(PathOf(file)) is { Exists: true } there && there.Length == file.Size;

    private HashSet<string> FindReady() => HasProgram ? [.. _files.Keys.Where(l => _files[l].All(IsHere))] : [];

    private List<ModelFile> Missing(string language) =>
        [.. _archive is not null && !HasProgram ? [_archive] : Array.Empty<ModelFile>(), .. _files[language].Where(f => !IsHere(f))];

    // Its fingerprint was checked, so it is our own archive. Moved into place at the end, so half a program is never started.
    private void Unpack(string archive)
    {
        var unfinished = ProgramFolder + ".part";
        if (Directory.Exists(unfinished)) Directory.Delete(unfinished, recursive: true);
        ZipFile.ExtractToDirectory(archive, unfinished);
        if (Directory.Exists(ProgramFolder)) Directory.Delete(ProgramFolder, recursive: true);
        Directory.Move(unfinished, ProgramFolder);
        File.Delete(archive);
        foreach (var old in Directory.GetDirectories(Path.GetDirectoryName(ProgramFolder)!).Where(d => d != ProgramFolder))
        {
            try
            {
                Directory.Delete(old, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Still running. The next version removes it.
            }
        }
    }

    // Written into the build by release.ps1. A build without it has no voice program to download.
    private static ModelFile? ArchiveOfThisVersion() =>
        typeof(VoiceModels).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "VoiceArchive")?.Value?.Split('|') is [var address, var name, var size, var sha256]
            ? new ModelFile("program", name, address, long.Parse(size, System.Globalization.CultureInfo.InvariantCulture), sha256)
            : null;

    private void Report(string language, int progress)
    {
        lock (_gate)
        {
            if (_current == (language, progress)) return;
            _current = (language, progress);
        }

        Changed?.Invoke();
    }

    private static async Task<Stream> OpenOnline(ModelFile file, CancellationToken stop)
    {
        // Kept until the process ends, as it is used once or twice ever.
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        var answer = await client.GetAsync(new Uri(file.Address + file.Name), HttpCompletionOption.ResponseHeadersRead, stop).ConfigureAwait(false);
        answer.EnsureSuccessStatusCode();
        return await answer.Content.ReadAsStreamAsync(stop).ConfigureAwait(false);
    }
}
