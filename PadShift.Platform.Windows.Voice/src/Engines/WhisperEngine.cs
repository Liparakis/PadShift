using System.Text;
using Whisper.net;
using Whisper.net.LibraryLoader;

namespace PadShift.Platform.Windows.Voice.Engines;

/// <summary>OpenAI Whisper large-v3-turbo through whisper.cpp. Understands Greek well, but takes many seconds without a graphics card.</summary>
internal sealed class WhisperEngine : ISpeechEngine
{
    public const string File = "ggml-large-v3-turbo-q5_0.bin";
    private readonly WhisperFactory _factory;
    private readonly string _language;

    public WhisperEngine(string folder, string language)
    {
        _language = language;
        RuntimeOptions.RuntimeLibraryOrder = [RuntimeLibrary.Vulkan];
        _factory = WhisperFactory.FromPath(Path.Combine(folder, File));
    }

    public string Transcribe(float[] sound, string? hints) => TranscribeAsync(sound, hints).GetAwaiter().GetResult();

    private async Task<string> TranscribeAsync(float[] sound, string? hints)
    {
        var builder = _factory.CreateBuilder().WithLanguage(_language).WithThreads(4);
        if (hints is not null) builder.WithPrompt(hints);
        await using var processor = builder.Build();
        var text = new StringBuilder();
        await foreach (var part in processor.ProcessAsync(sound).ConfigureAwait(false)) text.Append(part.Text);
        return text.ToString().Trim();
    }

    public void Dispose() => _factory.Dispose();
}
