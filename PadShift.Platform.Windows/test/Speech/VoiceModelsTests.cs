using System.IO.Compression;
using System.Security.Cryptography;
using PadShift.Platform.Windows.Speech;

namespace PadShift.Platform.Windows.Tests.Speech;

public sealed class VoiceModelsTests : IDisposable {
    private readonly List<string> _asked = [];
    private readonly string _folder = Directory.CreateTempSubdirectory("padshift-voice-").FullName;
    private readonly Dictionary<string, byte[]> _online = [];
    private bool _canPrepare = true, _leavesBroken;

    public void Dispose() {
        Directory.Delete(_folder, true);
    }

    private ModelFile Offer(string name, byte[] content) {
        _online[name] = content;
        return new ModelFile(name, "", content.Length, Convert.ToHexStringLower(SHA256.HashData(content)));
    }

    // With the other slash, since the clean-up of old programs once took such a folder for another one.
    private VoiceModels Make(ModelFile model, ModelFile? archive) {
        return new VoiceModels(
            _folder.Replace('\\', '/'), [model], (file, _) => {
                _asked.Add(file.Name);
                return Task.FromResult<Stream>(new MemoryStream(_online[file.Name]));
            }, Run, archive, Path.Combine(_folder, "nothing")
        );
    }

    private Task<string> Run(string program, string[] arguments, CancellationToken stop) {
        Assert.True(File.Exists(program));
        if (arguments[0] == "cards") return Task.FromResult("a-1 Fast Card 9\nb-2 Built in\n");
        var target = Path.Combine(_folder, arguments[0] == "graphics" ? "graphics" : "prepared");
        Directory.CreateDirectory(_canPrepare ? target : target + ".part");
        if (_leavesBroken) Directory.CreateDirectory(target);
        if (arguments is ["graphics", _, var card] && Directory.Exists(target))
            File.WriteAllText(Path.Combine(target, "card.txt"), card);
        return _canPrepare ? Task.FromResult("") : throw new InvalidDataException();
    }

    private ModelFile Archive(byte version = 1) {
        using var zip = new MemoryStream();
        using (var archive = new ZipArchive(zip, ZipArchiveMode.Create, true))
        using (var entry = archive.CreateEntry("PadShift.Platform.Windows.Voice.exe").Open())
            entry.Write([version]);
        return Offer("voice.zip", zip.ToArray());
    }

    [Fact]
    public async Task EverythingIsFetchedOnceAndCanBeDeleted() {
        var (model, archive) = (Offer("model.bin", new byte[300_000]), Archive());
        var models = Make(model, archive);
        Assert.False(models.IsReady);
        await models.DownloadAsync();
        Assert.True(models.IsReady);
        Assert.False(Directory.Exists(Path.Combine(_folder, "download")));
        await models.DownloadAsync();
        Assert.Equal(["voice.zip", "model.bin"], _asked);
        Assert.True(Make(model, archive).IsReady);
        models.Remove();
        Assert.False(models.IsReady);
    }

    [Fact]
    public async Task ANewVersionOnlyNeedsItsProgram() {
        var model = Offer("model.bin", new byte[1000]);
        await Make(model, Archive()).DownloadAsync();
        _asked.Clear();
        var updated = Make(model, Archive(2));
        Assert.True(updated is { IsReady: false, NeedsOnlyProgram: true });
        await updated.DownloadAsync();
        Assert.True(updated.IsReady);
        Assert.Equal(["voice.zip"], _asked);
        Assert.Single(Directory.GetDirectories(Path.Combine(_folder, "program")));
    }

    [Fact]
    public async Task AFileThatWasChangedIsThrownAway() {
        var model = Offer("model.bin", new byte[1000]);
        foreach (var changed in (byte[][]) [[.. Enumerable.Repeat((byte) 7, 1000)], new byte[2000]]) {
            _online["model.bin"] = changed;
            var models = Make(model, Archive());
            await models.DownloadAsync();
            Assert.True(models.State is { IsReady: false, HasFailed: true, Progress: null });
            Assert.False(File.Exists(Path.Combine(_folder, "download", "model.bin")));
            Assert.False(File.Exists(Path.Combine(_folder, "download", "model.bin.part")));
        }
    }

    [Fact]
    public async Task WhenPreparingFailsTheNextTryDoesNotDownloadAgain() {
        _canPrepare = false;
        var models = Make(Offer("model.bin", new byte[1000]), Archive());
        await models.DownloadAsync();
        Assert.True(models.State is { IsReady: false, IsPreparing: false, HasFailed: true });
        Assert.False(Directory.Exists(Path.Combine(_folder, "prepared.part")));
        _canPrepare = true;
        await models.DownloadAsync();
        Assert.True(models.IsReady);
        Assert.Equal(["voice.zip", "model.bin"], _asked);
    }

    [Fact]
    public async Task AVersionWithoutAVoiceProgramDownloadsNothing() {
        var models = Make(Offer("model.bin", [1]), null);
        await models.DownloadAsync();
        Assert.Null(models.Program);
        Assert.Empty(_asked);
    }

    [Fact]
    public async Task TheGraphicsCardIsUsedOnlyWhenItWorks() {
        var (model, archive) = (Offer("model.bin", new byte[1000]), Archive());
        var models = Make(model, archive);
        await models.UseCardAsync("b-2");
        Assert.Null(models.Card); // Nothing to use yet.
        await models.DownloadAsync();

        // As when the program that was stopped is not quite gone.
        Directory.CreateDirectory(Path.Combine(_folder, "graphics.part"));
        var held = File.Create(Path.Combine(_folder, "graphics.part", "encoder.weights"));
        _ = Task.Delay(300).ContinueWith(_ => held.Dispose());
        (_canPrepare, _leavesBroken) = (false, true);
        await models.UseCardAsync("b-2");
        Assert.True(models.State is { IsReady: true, HasCardFailed: true, HasFailed: false, IsPreparing: false });
        Assert.False(Directory.Exists(Path.Combine(_folder, "graphics")));
        Assert.False(Directory.Exists(Path.Combine(_folder, "graphics.part")));

        (_canPrepare, _leavesBroken) = (true, false);
        await models.UseCardAsync("b-2");
        Assert.Equal("b-2", models.Card);
        Assert.False(models.State.HasCardFailed);
        Assert.Equal("b-2", Make(model, archive).Card);
        await models.FindCardsAsync();
        Assert.Equal([new VoiceCard("a-1", "Fast Card 9"), new VoiceCard("b-2", "Built in")], models.Cards);
        models.UseProcessor();
        Assert.True(models is { IsReady: true, Card: null });
    }
}
