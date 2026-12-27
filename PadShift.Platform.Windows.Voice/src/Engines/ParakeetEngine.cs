using System.Text;

namespace PadShift.Platform.Windows.Voice.Engines;

/// <summary>NVIDIA Parakeet TDT 0.6b v3, on the processor. The encoder listens to everything at once, then the words are read off step by step.</summary>
/// <remarks>Chosen by comparison, see <c>docs/VOICE.md</c>. Its buffers are made once and cleared after use, since they hold speech.</remarks>
internal sealed unsafe class ParakeetEngine : ISpeechEngine
{
    private const int EncoderSize = 1024, StateSize = 640, StateLayers = 2, Jumps = 5;
    // As in the training of the model. Without it the same moment could be read forever.
    private const int MostTokensAtOnce = 5;
    private const int WarmUpSamples = Listening.VoiceSession.Rate / 4;
    private const string Prepared = "prepared", Tokens = "tokens.txt";
    private static readonly string[] Parts = ["encoder", "decoder", "joiner"];

    private readonly OnnxModel _encoder, _decoder, _joiner;
    private readonly string[] _tokens;
    private readonly SpeechFeatures _features = new();
    private readonly float[] _heard = new float[SpeechFeatures.Bands * SpeechFeatures.FramesOf(Listening.VoiceSession.LongestParts * Listening.VoiceSession.PartSamples)];
    private readonly float[] _moment = new float[EncoderSize], _start = new float[StateLayers * StateSize];
    private readonly StringBuilder _text = new();

    /// <param name="models">Where <see cref="Prepare"/> put its files.</param>
    /// <exception cref="FileNotFoundException">There are none.</exception>
    public ParakeetEngine(string models)
    {
        var folder = Path.Combine(models, Prepared);
        if (!File.Exists(Path.Combine(folder, Tokens))) throw new FileNotFoundException("The speech model is missing.");
        // Each line is a piece of a word and its number. The last one stands for "nothing new".
        _tokens = [.. File.ReadLines(Path.Combine(folder, Tokens)).Select(line => line[..line.LastIndexOf(' ')]).Select(token => token is ['<', _, .., '>'] ? "" : token.Replace('▁', ' '))];
        var reading = Task.Run(() => ReadAhead(Path.Combine(folder, Parts[0] + ".weights")));
        _encoder = new OnnxModel(PathOf(folder, 0), 0, ["audio_signal", "length"], ["outputs", "encoded_lengths"]);
        _decoder = new OnnxModel(PathOf(folder, 1), 1, ["targets", "target_length", "states.1", "onnx::Slice_3"], ["outputs", "prednet_lengths", "states", "162"]);
        _joiner = new OnnxModel(PathOf(folder, 2), 1, ["encoder_outputs", "decoder_outputs"], ["outputs"]);
        // Whether it could read ahead only matters for speed. The first real sentence is then as fast as all others.
        Task.WaitAny(reading);
        Transcribe(new float[WarmUpSamples]);
    }

    /// <summary>Makes what was downloaded ready for this processor. Needed once. A folder that is complete appears at the end, or none.</summary>
    public static void Prepare(string downloaded, string models)
    {
        var (unfinished, finished) = (Path.Combine(models, Prepared + ".part"), Path.Combine(models, Prepared));
        foreach (var old in (string[])[unfinished, finished]) if (Directory.Exists(old)) Directory.Delete(old, recursive: true);
        Directory.CreateDirectory(unfinished);
        for (var i = 0; i < Parts.Length; i++) OnnxModel.Prepare(Path.Combine(downloaded, Parts[i] + ".int8.onnx"), PathOf(unfinished, i));
        File.Copy(Path.Combine(downloaded, Tokens), Path.Combine(unfinished, Tokens));
        Directory.Move(unfinished, finished);
    }

    public string Transcribe(ReadOnlySpan<float> sound)
    {
        var frames = SpeechFeatures.FramesOf(sound.Length);
        if (frames == 0) return "";
        var heard = _heard.AsSpan(0, frames * SpeechFeatures.Bands);
        Span<nint> encoded = [0, 0];
        try
        {
            _features.Compute(sound, heard);
            Encode(frames, encoded);
            var moments = (int)*(long*)OnnxRuntime.DataOf(encoded[1]);
            Read(new ReadOnlySpan<float>(OnnxRuntime.DataOf(encoded[0]), OnnxRuntime.CountOf(encoded[0])), moments);
            return _text.ToString().Trim();
        }
        finally
        {
            Free(encoded);
            heard.Clear();
            Array.Clear(_moment);
            _text.Clear();
        }
    }

    public void Dispose()
    {
        _encoder.Dispose();
        _decoder.Dispose();
        _joiner.Dispose();
    }

    // Opening the model uses the processor and hardly the disk, so both can go on at once.
    private static void ReadAhead(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 0, FileOptions.SequentialScan);
        var part = new byte[1 << 20];
        while (file.Read(part) > 0)
        {
        }
    }

    private static string PathOf(string folder, int part) => Path.Combine(folder, Parts[part] + ".onnx");

    private void Encode(int frames, Span<nint> outputs)
    {
        long length = frames;
        Span<nint> inputs = [0, 0];
        fixed (float* heard = _heard)
        {
            try
            {
                inputs[0] = OnnxRuntime.MakeTensor(heard, 1, SpeechFeatures.Bands, frames);
                inputs[1] = OnnxRuntime.MakeTensor(&length, 1);
                _encoder.Run(inputs, outputs);
            }
            finally
            {
                Free(inputs);
            }
        }
    }

    // The joiner looks at one moment and the words so far. It says which piece comes next, and how far to go on.
    private void Read(ReadOnlySpan<float> encoded, int moments)
    {
        var (width, nothing) = (encoded.Length / EncoderSize, _tokens.Length - 1);
        moments = Math.Min(moments, width);
        var (token, one, tokensHere) = (nothing, 1, 0);
        // Token, its length, the two states. Then what the decoder gives: its output, a length, the two new states.
        Span<nint> into = [0, 0, 0, 0], from = [0, 0, 0, 0], join = [0, 0], joined = [0];
        fixed (float* moment = _moment, start = _start)
        {
            try
            {
                into[0] = OnnxRuntime.MakeTensor(&token, 1, 1);
                into[1] = OnnxRuntime.MakeTensor(&one, 1);
                into[2] = OnnxRuntime.MakeTensor(start, StateLayers, 1, StateSize);
                into[3] = OnnxRuntime.MakeTensor(start, StateLayers, 1, StateSize);
                join[0] = OnnxRuntime.MakeTensor(moment, 1, EncoderSize, 1);
                Decode(into, from, join);
                for (var at = 0; at < moments;)
                {
                    for (var i = 0; i < EncoderSize; i++) _moment[i] = encoded[i * width + at];
                    _joiner.Run(join, joined);
                    var scores = new ReadOnlySpan<float>(OnnxRuntime.DataOf(joined[0]), nothing + 1 + Jumps);
                    var next = LargestOf(scores[..(nothing + 1)]);
                    var jump = LargestOf(scores[(nothing + 1)..]);
                    OnnxRuntime.Free(ref joined[0]);
                    if (next != nothing)
                    {
                        _text.Append(_tokens[next]);
                        token = next;
                        tokensHere++;
                        Decode(into, from, join);
                    }

                    if (jump == 0 && (next == nothing || tokensHere >= MostTokensAtOnce)) jump = 1;
                    if (jump > 0) tokensHere = 0;
                    at += jump;
                }
            }
            finally
            {
                Free(into);
                Free(from);
                Free(join);
                Free(joined);
            }
        }
    }

    // Goes on by one token. The new states take the place of the old ones.
    private void Decode(Span<nint> into, Span<nint> from, Span<nint> join)
    {
        _decoder.Run(into, from);
        OnnxRuntime.Free(ref from[1]);
        Take(ref join[1], ref from[0]);
        Take(ref into[2], ref from[2]);
        Take(ref into[3], ref from[3]);
    }

    private static void Take(ref nint old, ref nint replacement)
    {
        OnnxRuntime.Free(ref old);
        (old, replacement) = (replacement, 0);
    }

    private static int LargestOf(ReadOnlySpan<float> scores)
    {
        var largest = 0;
        for (var i = 1; i < scores.Length; i++) if (scores[i] > scores[largest]) largest = i;
        return largest;
    }

    private static void Free(Span<nint> tensors)
    {
        foreach (ref var tensor in tensors) OnnxRuntime.Free(ref tensor);
    }
}
