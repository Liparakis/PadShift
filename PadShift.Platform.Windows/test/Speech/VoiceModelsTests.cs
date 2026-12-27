using System.IO.Compression;
using System.Security.Cryptography;
using PadShift.Platform.Windows.Speech;

namespace PadShift.Platform.Windows.Tests.Speech;

public sealed class VoiceModelsTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("padshift-voice-").FullName;
    private readonly Dictionary<string, byte[]> _online = [];
    private readonly List<string> _asked = [];

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private ModelFile Offer(string folder, string name, byte[] content)
    {
        _online[name] = content;
        return new ModelFile(folder, name, "", content.Length, Convert.ToHexStringLower(SHA256.HashData(content)));
    }

    private VoiceModels Make(ModelFile model, ModelFile? archive) => new(_folder, new Dictionary<string, ModelFile[]> { ["en"] = [model] }, (file, _) =>
    {
        _asked.Add(file.Name);
        return Task.FromResult<Stream>(new MemoryStream(_online[file.Name]));
    }, archive, Path.Combine(_folder, "nothing"));

    private ModelFile Archive()
    {
        using var zip = new MemoryStream();
        using (var archive = new ZipArchive(zip, ZipArchiveMode.Create, leaveOpen: true))
        using (var entry = archive.CreateEntry("PadShift.Platform.Windows.Voice.exe").Open())
            entry.Write([1, 2, 3]);
        return Offer("program", "voice.zip", zip.ToArray());
    }

    [Fact]
    public async Task EverythingIsFetchedOnceAndCanBeDeleted()
    {
        var (model, archive) = (Offer("m", "model.bin", new byte[300_000]), Archive());
        var models = Make(model, archive);
        Assert.False(models.IsReady("en"));
        await models.DownloadAsync("en");
        Assert.True(models.IsReady("en"));
        Assert.True(File.Exists(models.Program));
        await models.DownloadAsync("en");
        Assert.Equal(["voice.zip", "model.bin"], _asked);
        Assert.True(Make(model, archive).IsReady("en"));
        models.Remove("en");
        Assert.False(models.IsReady("en"));
    }

    [Fact]
    public async Task AFileThatWasChangedIsThrownAway()
    {
        var model = Offer("m", "model.bin", new byte[1000]);
        _online["model.bin"] = [.. Enumerable.Repeat((byte)7, 1000)];
        var models = Make(model, Archive());
        await models.DownloadAsync("en");
        Assert.True(models.StateOf("en") is { IsReady: false, HasFailed: true, Progress: null });
        Assert.Empty(Directory.GetFiles(Path.Combine(_folder, "m")));

        _online["model.bin"] = new byte[2000];
        await models.DownloadAsync("en");
        Assert.True(models.StateOf("en").HasFailed);
        Assert.Empty(Directory.GetFiles(Path.Combine(_folder, "m")));
    }

    [Fact]
    public void AVersionWithoutAVoiceProgramSaysSo()
    {
        var models = Make(Offer("m", "model.bin", [1]), null);
        Assert.Null(models.Program);
        Assert.False(models.IsReady("en"));
    }
}
