using SherpaOnnx;

namespace PadShift.Platform.Windows.Voice.Engines;

/// <summary>NVIDIA Parakeet 0.6b v3 through sherpa-onnx. Fast without a graphics card. Its Greek is not good enough, and it takes no hints.</summary>
internal sealed class ParakeetEngine : ISpeechEngine
{
    public static readonly string[] Files = ["encoder.int8.onnx", "decoder.int8.onnx", "joiner.int8.onnx", "tokens.txt"];
    private readonly OfflineRecognizer _recognizer;

    public ParakeetEngine(string folder)
    {
        var config = new OfflineRecognizerConfig();
        config.ModelConfig.Transducer.Encoder = Path.Combine(folder, Files[0]);
        config.ModelConfig.Transducer.Decoder = Path.Combine(folder, Files[1]);
        config.ModelConfig.Transducer.Joiner = Path.Combine(folder, Files[2]);
        config.ModelConfig.Tokens = Path.Combine(folder, Files[3]);
        config.ModelConfig.ModelType = "nemo_transducer";
        config.ModelConfig.NumThreads = Math.Clamp(Environment.ProcessorCount / 2, 1, 4);
        _recognizer = new OfflineRecognizer(config);
    }

    public string Transcribe(float[] sound, string? hints)
    {
        using var stream = _recognizer.CreateStream();
        stream.AcceptWaveform(Listening.VoiceSession.Rate, sound);
        _recognizer.Decode(stream);
        return stream.Result.Text.Trim();
    }

    public void Dispose() => _recognizer.Dispose();
}
