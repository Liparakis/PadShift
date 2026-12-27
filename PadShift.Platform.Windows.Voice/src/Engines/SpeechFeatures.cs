namespace PadShift.Platform.Windows.Voice.Engines;

/// <summary>Turns sound into what the model hears: how loud each of 128 pitch bands is, a hundred times a second.</summary>
/// <remarks>
///     Has to do the same as the training of the model did (NVIDIA NeMo, <c>AudioToMelSpectrogramPreprocessor</c> with its
///     settings for
///     Parakeet). One call at a time. Its buffers are made once and cleared after use, since they hold speech.
/// </remarks>
internal sealed class SpeechFeatures {
    public const int Bands = 128;
    private const int Rate = 16000, Step = Rate / 100, Window = Rate / 40, Size = 512, Half = Size / 2;
    private const float Emphasis = 0.97f, Smallest = 1f / (1 << 24);
    private readonly (int From, float[] Weights)[] _bands = new (int, float[])[Bands];
    private readonly int[] _order = new int[Size];
    private readonly float[] _real = new float[Size], _imaginary = new float[Size], _power = new float[Half + 1];
    private readonly float[] _window = new float[Window], _cosine = new float[Half], _sine = new float[Half];

    public SpeechFeatures() {
        for (var i = 0; i < Window; i++) _window[i] = (float) (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (Window - 1)));
        for (var i = 0; i < Half; i++) {
            (_cosine[i], _sine[i]) = ((float) Math.Cos(2 * Math.PI * i / Size),
                (float) -Math.Sin(2 * Math.PI * i / Size));
        }

        for (var i = 0; i < Size; i++) _order[i] = (_order[i >> 1] >> 1) | ((i & 1) == 1 ? Half : 0);
        for (var band = 0; band < Bands; band++) _bands[band] = MakeBand(band);
    }

    public static int FramesOf(int samples) {
        return samples / Step;
    }

    /// <param name="features">All frames of the first band, then all of the second, and so on.</param>
    /// <param name="width">How much room each band has. What is not needed stays as it is.</param>
    public void Compute(ReadOnlySpan<float> sound, Span<float> features, int width) {
        var frames = FramesOf(sound.Length);
        for (var frame = 0; frame < frames; frame++) {
            Load(sound, frame * Step - Window / 2);
            Transform();
            for (var i = 0; i <= Half; i++) _power[i] = _real[i] * _real[i] + _imaginary[i] * _imaginary[i];
            for (var band = 0; band < Bands; band++) {
                var (from, weights) = _bands[band];
                var sum = 0f;
                for (var i = 0; i < weights.Length; i++) sum += weights[i] * _power[from + i];
                features[band * width + frame] = MathF.Log(sum + Smallest);
            }
        }

        for (var band = 0; band < Bands; band++) Normalize(features.Slice(band * width, frames));
        foreach (var buffer in (ReadOnlySpan<float[]>) [_real, _imaginary, _power]) Array.Clear(buffer);
    }

    // Silence before the start and after the end.
    private void Load(ReadOnlySpan<float> sound, int start) {
        Array.Clear(_real);
        Array.Clear(_imaginary);
        for (var i = Math.Max(0, -start); i < Window && start + i < sound.Length; i++) {
            var at = start + i;
            var sample = at == 0 ? sound[0] : sound[at] - Emphasis * sound[at - 1];
            _real[_order[i + (Size - Window) / 2]] = sample * _window[i];
        }
    }

    // The usual fast Fourier transform. The input is in bit-reversed order already.
    private void Transform() {
        for (var length = 2; length <= Size; length <<= 1) {
            var (half, step) = (length >> 1, Size / length);
            for (var start = 0; start < Size; start += length) {
                for (var k = 0; k < half; k++) {
                    var (a, b) = (start + k, start + k + half);
                    var (cosine, sine) = (_cosine[k * step], _sine[k * step]);
                    var real = _real[b] * cosine - _imaginary[b] * sine;
                    var imaginary = _real[b] * sine + _imaginary[b] * cosine;
                    (_real[b], _imaginary[b]) = (_real[a] - real, _imaginary[a] - imaginary);
                    _real[a] += real;
                    _imaginary[a] += imaginary;
                }
            }
        }
    }

    private static void Normalize(Span<float> band) {
        var mean = 0d;
        foreach (var value in band) mean += value;
        mean /= Math.Max(1, band.Length);
        var variance = 0d;
        foreach (var value in band) variance += (value - mean) * (value - mean);
        var scale = 1 / (Math.Sqrt(variance / Math.Max(1, band.Length - 1)) + 1e-5);
        for (var i = 0; i < band.Length; i++) band[i] = (float) ((band[i] - mean) * scale);
    }

    // A triangle between the middles of its neighbours, evenly spaced on the Slaney scale of pitch.
    private static (int From, float[] Weights) MakeBand(int band) {
        var step = PitchOf(Rate / 2.0) / (Bands + 1);
        var (low, middle, high) = (FrequencyOf(band * step), FrequencyOf((band + 1) * step),
            FrequencyOf((band + 2) * step));
        var weights = Enumerable.Range(0, Half + 1).Select(i => (double) i * Rate / Size)
                                .Select(f => (float) (Math.Max(
                                        0, Math.Min((f - low) / (middle - low), (high - f) / (high - middle))
                                    ) * 2 / (high - low))
                                ).ToArray();
        var from = Array.FindIndex(weights, w => w > 0);
        return from < 0 ? (0, []) : (from, weights[from..(Array.FindLastIndex(weights, w => w > 0) + 1)]);
    }

    private static double PitchOf(double frequency) {
        return frequency <= 1000 ? frequency * 3 / 200 : 15 + Math.Log(frequency / 1000) * 27 / Math.Log(6.4);
    }

    private static double FrequencyOf(double pitch) {
        return pitch <= 15 ? pitch * 200 / 3 : 1000 * Math.Exp((pitch - 15) * Math.Log(6.4) / 27);
    }
}
