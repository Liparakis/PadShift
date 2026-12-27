using System.Text;
using PadShift.Platform.Windows.Voice.Listening;

namespace PadShift.Platform.Windows.Voice.Engines;

/// <summary>
///     NVIDIA Parakeet TDT 0.6b v3. Its encoder listens to everything at once and does nearly all the work, on the
///     processor or a graphics card. Then the words are read off step by step, always on the processor.
/// </summary>
/// <remarks>
///     Chosen by comparison, see <c>docs/VOICE.md</c>. Its buffers are made once and cleared after use, since they
///     hold speech.
/// </remarks>
internal sealed unsafe class ParakeetEngine : ISpeechEngine {
    private const int EncoderSize = 1024, StateSize = 640, StateLayers = 2, Jumps = 5;

    // As in the training of the model. Without it the same moment could be read forever.
    private const int MostTokensAtOnce = 5;
    private const int WarmUpSamples = VoiceSession.Rate / 4;
    private const string Prepared = "prepared", Graphics = "graphics", Tokens = "tokens.txt", Card = "card.txt";
    private static readonly string[] Parts = ["encoder", "decoder", "joiner"];

    // A graphics card has to set itself up again for each new length, which takes longer than the work. So there are
    // only these, in frames.
    private static readonly int[] LengthsOnGraphicsCard =
        [1000, 2000, SpeechFeatures.FramesOf(VoiceSession.LongestParts * VoiceSession.PartSamples)];

    private readonly OnnxModel _decoder, _joiner;

    // Null only when opening it failed.
    private readonly OnnxModel? _encoder;
    private readonly SpeechFeatures _features = new();

    private readonly float[] _heard = new float[SpeechFeatures.Bands *
                                                SpeechFeatures.FramesOf(
                                                    VoiceSession.LongestParts *
                                                    VoiceSession.PartSamples
                                                )];

    private readonly float[] _moment = new float[EncoderSize], _start = new float[StateLayers * StateSize];

    // The rest always uses the one of the processor.
    private readonly OnnxRuntime _runtime = OnnxRuntime.Processor, _encoderRuntime;
    private readonly StringBuilder _text = new();
    private readonly string[] _tokens;

    private readonly bool _usesGraphicsCard;

    /// <param name="models">Where <see cref="Prepare" /> put its files.</param>
    /// <exception cref="FileNotFoundException">There are none.</exception>
    /// <exception cref="GraphicsCardException">It should be used, but cannot.</exception>
    public ParakeetEngine(string models) {
        var folder = Path.Combine(models, Prepared);
        if (!File.Exists(Path.Combine(folder, Tokens))) throw new FileNotFoundException("The speech model is missing.");
        // Each line is a piece of a word and its number. The last one stands for "nothing new".
        _tokens = [
            .. File.ReadLines(Path.Combine(folder, Tokens)).Select(line => line[..line.LastIndexOf(' ')])
                   .Select(token => token is ['<', _, .., '>'] ? "" : token.Replace('▁', ' '))
        ];
        _decoder = new OnnxModel(
            _runtime, PathOf(folder, 1), 1, ["targets", "target_length", "states.1", "onnx::Slice_3"],
            ["outputs", "prednet_lengths", "states", "162"]
        );
        _joiner = new OnnxModel(_runtime, PathOf(folder, 2), 1, ["encoder_outputs", "decoder_outputs"], ["outputs"]);
        _usesGraphicsCard = UsesGraphicsCard(models);
        var encoder = PathOf(_usesGraphicsCard ? Path.Combine(models, Graphics) : folder, 0);
        var reading = Task.Run(() => ReadAhead(Path.ChangeExtension(encoder, ".weights")));
        try {
            _encoderRuntime = _usesGraphicsCard ? OnnxRuntime.Graphics : _runtime;
            var card = _usesGraphicsCard ? FindCard(models) : 0;
            _encoder = new OnnxModel(
                _encoderRuntime, encoder, 0, ["audio_signal", "length"], ["outputs", "encoded_lengths"], card
            );
            // Whether it could read ahead only matters for speed. The first real sentence is then as fast as all
            // others.
            Task.WaitAny(reading);
            Transcribe(new float[WarmUpSamples]);
        } catch (Exception e) when (_usesGraphicsCard && e is InvalidOperationException or DllNotFoundException
                                        or EntryPointNotFoundException or GraphicsCardException) {
            Dispose();
            throw e as GraphicsCardException ?? new GraphicsCardException(e);
        }
    }

    public string Transcribe(ReadOnlySpan<float> sound) {
        var frames = SpeechFeatures.FramesOf(sound.Length);
        if (frames == 0) return "";
        var width = _usesGraphicsCard ? LengthsOnGraphicsCard.First(length => length >= frames) : frames;
        var heard = _heard.AsSpan(0, width * SpeechFeatures.Bands);
        Span<nint> encoded = [0, 0];
        try {
            _features.Compute(sound, heard, width);
            Encode(frames, width, encoded);
            var moments = (int) *(long*) _encoderRuntime.DataOf(encoded[1]);
            Read(
                new ReadOnlySpan<float>(_encoderRuntime.DataOf(encoded[0]), _encoderRuntime.CountOf(encoded[0])),
                moments
            );
            return _text.ToString().Trim();
        } finally {
            Free(_encoderRuntime, encoded);
            heard.Clear();
            Array.Clear(_moment);
            _text.Clear();
        }
    }

    public void Dispose() {
        _encoder?.Dispose();
        _decoder.Dispose();
        _joiner.Dispose();
    }

    public static bool UsesGraphicsCard(string models) {
        return File.Exists(Path.Combine(models, Graphics, Card));
    }

    /// <summary>
    ///     Makes a second encoder, for graphics cards, unless there is one, and tries it on this card. From then on it is
    ///     used. Deleting its folder ends that.
    /// </summary>
    /// <param name="card">See <see cref="GraphicsCard.Id" />.</param>
    /// <exception cref="GraphicsCardException">
    ///     It does not work here. Then the folder has to be deleted, as after a driver
    ///     that ended the whole program.
    /// </exception>
    public static void PrepareGraphicsCard(string models, string card) {
        var (unfinished, finished) = (Path.Combine(models, Graphics + ".part"), Path.Combine(models, Graphics));
        if (!UsesGraphicsCard(models)) {
            MakeFolder(unfinished, finished);
            GraphicsModel.Convert(PathOf(Path.Combine(models, Prepared), 0), PathOf(unfinished, 0));
            Directory.Move(unfinished, finished);
        }

        File.WriteAllText(Path.Combine(finished, Card), card);
        new ParakeetEngine(models).Dispose();
    }

    /// <summary>
    ///     Makes what was downloaded ready for this processor. Needed once. A folder that is complete appears at the end,
    ///     or none.
    /// </summary>
    public static void Prepare(string downloaded, string models) {
        var (unfinished, finished) = (Path.Combine(models, Prepared + ".part"), Path.Combine(models, Prepared));
        MakeFolder(unfinished, finished);
        for (var i = 0; i < Parts.Length; i++)
            OnnxModel.Prepare(Path.Combine(downloaded, Parts[i] + ".int8.onnx"), PathOf(unfinished, i));
        File.Copy(Path.Combine(downloaded, Tokens), Path.Combine(unfinished, Tokens));
        Directory.Move(unfinished, finished);
    }

    // An earlier try may have ended halfway.
    private static void MakeFolder(string unfinished, string finished) {
        foreach (var old in (string[]) [unfinished, finished]) {
            if (Directory.Exists(old))
                Directory.Delete(old, true);
        }

        Directory.CreateDirectory(unfinished);
    }

    private static int FindCard(string models) {
        var id = File.ReadAllText(Path.Combine(models, Graphics, Card));
        return GraphicsCard.All().Find(c => c.Id == id)?.Place ??
               throw new InvalidOperationException("The graphics card is not in this computer any more.");
    }

    // Opening the model uses the processor and hardly the disk, so both can go on at once.
    private static void ReadAhead(string path) {
        using var file = new FileStream(
            path, FileMode.Open, FileAccess.Read, FileShare.Read, 0, FileOptions.SequentialScan
        );
        var part = new byte[1 << 20];
        while (file.Read(part) > 0) {
        }
    }

    private static string PathOf(string folder, int part) {
        return Path.Combine(folder, Parts[part] + ".onnx");
    }

    private void Encode(int frames, int width, Span<nint> outputs) {
        long length = frames;
        Span<nint> inputs = [0, 0];
        fixed (float* heard = _heard) {
            try {
                inputs[0] = _encoderRuntime.MakeTensor(heard, 1, SpeechFeatures.Bands, width);
                inputs[1] = _encoderRuntime.MakeTensor(&length, 1);
                _encoder!.Run(inputs, outputs);
            } catch (InvalidOperationException e) when (_usesGraphicsCard) {
                throw new GraphicsCardException(e);
            } finally {
                Free(_encoderRuntime, inputs);
            }
        }
    }

    // The joiner looks at one moment and the words so far. It says which piece comes next, and how far to go on.
    private void Read(ReadOnlySpan<float> encoded, int moments) {
        var (width, nothing) = (encoded.Length / EncoderSize, _tokens.Length - 1);
        moments = Math.Min(moments, width);
        var (token, one, tokensHere) = (nothing, 1, 0);
        // Token, its length, the two states. Then what the decoder gives: its output, a length, the two new states.
        Span<nint> into = [0, 0, 0, 0], from = [0, 0, 0, 0], join = [0, 0], joined = [0];
        fixed (float* moment = _moment, start = _start) {
            try {
                into[0] = _runtime.MakeTensor(&token, 1, 1);
                into[1] = _runtime.MakeTensor(&one, 1);
                into[2] = _runtime.MakeTensor(start, StateLayers, 1, StateSize);
                into[3] = _runtime.MakeTensor(start, StateLayers, 1, StateSize);
                join[0] = _runtime.MakeTensor(moment, 1, EncoderSize, 1);
                Decode(into, from, join);
                for (var at = 0; at < moments;) {
                    for (var i = 0; i < EncoderSize; i++) _moment[i] = encoded[i * width + at];
                    _joiner.Run(join, joined);
                    var scores = new ReadOnlySpan<float>(_runtime.DataOf(joined[0]), nothing + 1 + Jumps);
                    var next = LargestOf(scores[..(nothing + 1)]);
                    var jump = LargestOf(scores[(nothing + 1)..]);
                    _runtime.Free(ref joined[0]);
                    if (next != nothing) {
                        _text.Append(_tokens[next]);
                        token = next;
                        tokensHere++;
                        Decode(into, from, join);
                    }

                    if (jump == 0 && (next == nothing || tokensHere >= MostTokensAtOnce)) jump = 1;
                    if (jump > 0) tokensHere = 0;
                    at += jump;
                }
            } finally {
                Free(_runtime, into);
                Free(_runtime, from);
                Free(_runtime, join);
                Free(_runtime, joined);
            }
        }
    }

    // Goes on by one token. The new states take the place of the old ones.
    private void Decode(Span<nint> into, Span<nint> from, Span<nint> join) {
        _decoder.Run(into, from);
        _runtime.Free(ref from[1]);
        Take(ref join[1], ref from[0]);
        Take(ref into[2], ref from[2]);
        Take(ref into[3], ref from[3]);
    }

    private void Take(ref nint old, ref nint replacement) {
        _runtime.Free(ref old);
        (old, replacement) = (replacement, 0);
    }

    private static int LargestOf(ReadOnlySpan<float> scores) {
        var largest = 0;
        for (var i = 1; i < scores.Length; i++) {
            if (scores[i] > scores[largest])
                largest = i;
        }

        return largest;
    }

    private static void Free(OnnxRuntime runtime, Span<nint> tensors) {
        foreach (ref var tensor in tensors) runtime.Free(ref tensor);
    }
}
