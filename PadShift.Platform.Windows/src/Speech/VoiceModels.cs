using System.ComponentModel;
using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace PadShift.Platform.Windows.Speech;

/// <param name="Sha256">Of exactly this file. Anything else is thrown away.</param>
internal sealed record ModelFile(string Name, string Address, long Size, string Sha256);

/// <param name="Progress">In percent while downloading.</param>
/// <param name="IsPreparing">Everything is downloaded, and is being made ready for this processor or graphics card.</param>
/// <param name="Card">The <see cref="VoiceCard.Id"/> of the graphics card in use, or null for the processor.</param>
/// <param name="HasCardFailed">A graphics card was tried and cannot do it, so the processor is used.</param>
public sealed record ModelState(bool IsReady, int? Progress, bool IsPreparing, bool HasFailed, string? Card, bool HasCardFailed);

/// <param name="Id">Stays the same for this kind of card.</param>
public sealed record VoiceCard(string Id, string Name);

/// <summary>The speech model and the voice program on this computer, which are not part of PadShift's own download. Nothing is downloaded until the user asks for it, and nothing is ever sent.</summary>
/// <remarks>
/// Safe from any thread. One download at a time. <see cref="Changed"/> is raised on a background thread. The voice program turns
/// the downloaded model into the one it uses, which is larger but needs far less memory. The download is deleted then.
/// </remarks>
public sealed class VoiceModels : IDisposable
{
    private const string ProgramName = "PadShift.Platform.Windows.Voice.exe";
    private const string Parakeet = "https://huggingface.co/csukuangfj/sherpa-onnx-nemo-parakeet-tdt-0.6b-v3-int8/resolve/1b9656b62082e659d631466eedad15e7fa75b2e0/";

    private static readonly ModelFile[] Files =
    [
        new("encoder.int8.onnx", Parakeet, 653312901, "75746d7d8c3c386eb12e4a853f97bc821c577f2635aba078777ed3466c5dfd2f"),
        new("decoder.int8.onnx", Parakeet, 11845274, "0222a86147299d4dee90edf95b6d13827edb42ad8b7c9cf0b2582f030937c0b5"),
        new("joiner.int8.onnx", Parakeet, 6355277, "cbd02f3696e9944970111fb439d9c3fd365a80374565f13f2b9c7007d253fc98"),
        new("tokens.txt", Parakeet, 93939, "d58544679ea4bc6ac563d1f545eb7d474bd6cfa467f0a6e2c1dc1c7d37e3c35d"),
    ];

    private readonly Func<ModelFile, CancellationToken, Task<Stream>> _open;
    private readonly Func<string, string[], CancellationToken, Task<string>> _run;
    private readonly ModelFile[] _files;
    private readonly ModelFile? _archive;
    private readonly Lock _gate = new();
    private volatile bool _isReady;
    private volatile string? _card;
    private volatile IReadOnlyList<VoiceCard> _cards = [];
    // Guarded by _gate.
    private CancellationTokenSource? _download;
    private int _progress;
    private bool _isPreparing, _hasFailed, _hasCardFailed;

    /// <param name="folder">Made when it is needed.</param>
    /// <param name="besideApp">Where the voice program is when PadShift was built here, in which case it is not downloaded.</param>
    public VoiceModels(string folder, string besideApp) : this(folder, Files, OpenOnline, Run, ArchiveOfThisVersion(), besideApp)
    {
    }

    /// <param name="run">Runs the voice program with arguments, returns what it wrote, and throws when it fails. With "prepare" it makes the folder <c>prepared</c> out of <c>download</c>, with "graphics" the folder <c>graphics</c>. Until then it uses the same name with <c>.part</c>. With "cards" it lists the graphics cards.</param>
    internal VoiceModels(string folder, ModelFile[] files, Func<ModelFile, CancellationToken, Task<Stream>> open, Func<string, string[], CancellationToken, Task<string>> run, ModelFile? archive, string besideApp)
    {
        (Folder, _files, _open, _run) = (folder, files, open, run);
        if (File.Exists(Path.Combine(besideApp, ProgramName))) Program = Path.Combine(besideApp, ProgramName);
        else if ((_archive = archive) is not null) Program = Path.Combine(ProgramFolder, ProgramName);
        LookUp();
    }

    /// <summary>Where installed copies of PadShift keep the voice program and the model.</summary>
    public static string UsualFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PadShift Voice");

    public event Action? Changed;

    public string Folder { get; }

    /// <summary>The voice program, which may still have to be downloaded, or null when this version of PadShift has none.</summary>
    public string? Program { get; }

    /// <summary>Whether everything is here. It was looked up before, so this never reads the disk.</summary>
    public bool IsReady => _isReady;

    /// <summary>The graphics card in use, or null for the processor. Like <see cref="IsReady"/>, it was looked up before.</summary>
    public string? Card => _card;

    /// <summary>What <see cref="FindCards"/> found last.</summary>
    public IReadOnlyList<VoiceCard> Cards => _cards;

    /// <summary>True after an update of PadShift, whose voice program is a new one. The user already chose to have voice.</summary>
    public bool NeedsOnlyProgram => _archive is not null && HasModel && !HasProgram;

    public ModelState State
    {
        get
        {
            lock (_gate) return new(_isReady, _download is null || _isPreparing ? null : _progress, _isPreparing, _hasFailed, _card, _hasCardFailed);
        }
    }

    /// <summary>In megabytes, of what is not here yet.</summary>
    public int MissingSize => (int)(Missing().Sum(f => f.Size) / 1_000_000);

    // By fingerprint, so another version of PadShift never starts a program that it does not know.
    private string ProgramFolder => Path.Combine(Folder, "program", _archive!.Sha256[..16]);
    private string Downloads => Path.Combine(Folder, "download");
    private string Model => Path.Combine(Folder, "prepared");
    private string Unfinished => Model + ".part";
    private string Graphics => Path.Combine(Folder, "graphics");
    private string UnfinishedGraphics => Graphics + ".part";
    private string CardFile => Path.Combine(Graphics, "card.txt");
    private bool HasProgram => Program is not null && File.Exists(Program);
    // The voice program moves it into place when it is complete.
    private bool HasModel => Directory.Exists(Model);

    /// <summary>Starts a download, unless one is going on.</summary>
    public void Download() => _ = DownloadAsync();

    /// <summary>Makes a second model, for graphics cards, and tries it on this one. Used from then on, if it works.</summary>
    public void UseCard(string id) => _ = UseCardAsync(id);

    /// <summary>Looks up which graphics cards there are now. They can change, for example with one that is plugged in.</summary>
    public void FindCards() => _ = FindCardsAsync();

    internal Task DownloadAsync() => Work(FetchAll, isForCard: false);
    internal Task UseCardAsync(string id) => _isReady ? Work(stop => PrepareGraphics(id, stop), isForCard: true) : Task.CompletedTask;

    internal async Task FindCardsAsync()
    {
        if (!_isReady) return;
        try
        {
            var lines = await Task.Run(() => _run(Program!, ["cards"], CancellationToken.None)).ConfigureAwait(false);
            _cards = [.. lines.Split('\n', StringSplitOptions.TrimEntries).Select(line => line.Split(' ', 2)).Where(parts => parts.Length == 2).Select(parts => new VoiceCard(parts[0], parts[1]))];
        }
        catch (Exception e) when (e is IOException or InvalidDataException or Win32Exception)
        {
            // Then only the processor is offered.
        }

        Changed?.Invoke();
    }

    private async Task Work(Func<CancellationToken, Task> work, bool isForCard)
    {
        CancellationTokenSource stop;
        lock (_gate)
        {
            if (_download is not null || Program is null) return;
            (_download, _progress, _hasFailed, _hasCardFailed) = (stop = new CancellationTokenSource(), 0, false, false);
        }

        Changed?.Invoke();
        var isComplete = false;
        try
        {
            await Task.Run(() => work(stop.Token)).ConfigureAwait(false);
            isComplete = true;
        }
        catch (Exception e) when (e is IOException or HttpRequestException or InvalidDataException or UnauthorizedAccessException or OperationCanceledException or Win32Exception)
        {
            // Said on screen. The next try starts again with the file that is missing.
        }

        LookUp();
        lock (_gate)
        {
            var hasFailed = !isComplete && !stop.IsCancellationRequested;
            (_download, _isPreparing, _hasFailed, _hasCardFailed) = (null, false, hasFailed && !isForCard, hasFailed && isForCard);
            stop.Dispose();
        }

        Changed?.Invoke();
    }

    public void Stop()
    {
        lock (_gate) _download?.Cancel();
    }

    /// <summary>Deletes the model. The program is small and stays.</summary>
    /// <exception cref="IOException">It is in use.</exception>
    public void Remove() => Remove(Downloads, Unfinished, UnfinishedGraphics, Graphics, Model);

    /// <summary>Deletes the model for graphics cards, so the processor is used again.</summary>
    /// <exception cref="IOException">It is in use.</exception>
    public void UseProcessor() => Remove(Graphics);

    private void Remove(params string[] folders)
    {
        try
        {
            Delete(folders);
        }
        finally
        {
            LookUp();
            Changed?.Invoke();
        }
    }

    private static void Delete(params string[] folders)
    {
        foreach (var folder in folders) if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
    }

    // Windows lets go of the files of a program a moment after it has ended.
    private static async Task DeleteWhenFree(string folder)
    {
        const int tries = 30, intervalMs = 100;
        for (var i = 1; ; i++)
        {
            try
            {
                Delete(folder);
                return;
            }
            catch (Exception e) when (i < tries && e is IOException or UnauthorizedAccessException)
            {
                await Task.Delay(intervalMs).ConfigureAwait(false);
            }
        }
    }

    private void LookUp()
    {
        _isReady = HasProgram && HasModel;
        _card = File.Exists(CardFile) ? File.ReadAllText(CardFile) : null;
    }

    public void Dispose() => Stop();

    private async Task FetchAll(CancellationToken stop)
    {
        var files = Missing();
        var (total, received) = (files.Sum(f => f.Size), 0L);
        foreach (var file in files)
        {
            await Fetch(file, size => Report((int)((received + size) * 100 / total)), stop).ConfigureAwait(false);
            received += file.Size;
            if (file == _archive) Unpack(PathOf(file));
        }

        if (HasModel) return;
        await Prepare(Unfinished, stop, "prepare", Downloads, Folder).ConfigureAwait(false);
        if (!HasModel) throw new InvalidDataException("The model could not be prepared.");
        Delete(Downloads);
    }

    private async Task PrepareGraphics(string card, CancellationToken stop)
    {
        try
        {
            await Prepare(UnfinishedGraphics, stop, "graphics", Folder, card).ConfigureAwait(false);
        }
        catch
        {
            // It is put into place before it is tried, and a driver can end the whole program.
            File.Delete(CardFile);
            await DeleteWhenFree(Graphics).ConfigureAwait(false);
            throw;
        }
    }

    private async Task Prepare(string unfinished, CancellationToken stop, params string[] arguments)
    {
        lock (_gate) _isPreparing = true;
        Changed?.Invoke();
        try
        {
            await _run(Program!, arguments, stop).ConfigureAwait(false);
        }
        finally
        {
            // More than a gigabyte, when it did not get to the end.
            await DeleteWhenFree(unfinished).ConfigureAwait(false);
        }
    }

    private async Task Fetch(ModelFile file, Action<long> report, CancellationToken stop)
    {
        Directory.CreateDirectory(Downloads);
        var unfinished = PathOf(file) + ".part";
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
                    report(size);
                }
            }

            if (Convert.ToHexStringLower(hash.GetHashAndReset()) != file.Sha256) throw new InvalidDataException("This is not the expected file.");
            File.Move(unfinished, PathOf(file), overwrite: true);
        }
        finally
        {
            File.Delete(unfinished);
        }
    }

    private string PathOf(ModelFile file) => Path.Combine(Downloads, file.Name);

    // By name and size only, since checking half a gigabyte takes seconds. The fingerprint was checked when it arrived.
    private bool IsHere(ModelFile file) => new FileInfo(PathOf(file)) is { Exists: true } there && there.Length == file.Size;

    private List<ModelFile> Missing() =>
        [.. _archive is not null && !HasProgram ? [_archive] : Array.Empty<ModelFile>(), .. HasModel ? [] : _files.Where(f => !IsHere(f))];

    // Its fingerprint was checked, so it is our own archive. Moved into place at the end, so half a program is never started.
    private void Unpack(string archive)
    {
        var unfinished = ProgramFolder + ".part";
        if (Directory.Exists(unfinished)) Directory.Delete(unfinished, recursive: true);
        ZipFile.ExtractToDirectory(archive, unfinished);
        if (Directory.Exists(ProgramFolder)) Directory.Delete(ProgramFolder, recursive: true);
        Directory.Move(unfinished, ProgramFolder);
        File.Delete(archive);
        foreach (var old in Directory.GetDirectories(Path.GetDirectoryName(ProgramFolder)!).Where(d => Path.GetFileName(d) != Path.GetFileName(ProgramFolder)))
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
            ? new ModelFile(name, address, long.Parse(size, System.Globalization.CultureInfo.InvariantCulture), sha256)
            : null;

    private void Report(int progress)
    {
        lock (_gate)
        {
            if (_progress == progress) return;
            _progress = progress;
        }

        Changed?.Invoke();
    }

    private static async Task<string> Run(string program, string[] arguments, CancellationToken stop)
    {
        using var process = Process.Start(new ProcessStartInfo(program, arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 })!;
        try
        {
            var written = await process.StandardOutput.ReadToEndAsync(stop).ConfigureAwait(false);
            await process.WaitForExitAsync(stop).ConfigureAwait(false);
            if (process.ExitCode != 0) throw new InvalidDataException("The voice program could not do it.");
            return written;
        }
        catch (OperationCanceledException)
        {
            process.Kill();
            // Its files can only be deleted afterwards.
            await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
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
