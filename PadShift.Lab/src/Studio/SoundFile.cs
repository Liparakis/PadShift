using System.Buffers.Binary;

namespace PadShift.Lab.Studio;

/// <summary>Short sounds as WAV files. What comes out is always made again from the samples alone.</summary>
internal static class SoundFile {
    public const string Ending = ".wav";
    public const int LargestFile = 4 * 1024 * 1024;
    public const int MostSeconds = 3;
    private const int HeaderSize = 44;
    private const int Rate = 44_100;

    // Half of the loudest there is, so that a sound from someone else can never be much louder than the rest.
    private const float Loudest = 0.5f;

    public static bool IsOne(string name) {
        return name.EndsWith(Ending, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Reads a file from outside and writes it again as 16-bit samples, never too loud.</summary>
    /// <exception cref="FormatException">It is no WAV file that can be read, or too long.</exception>
    public static byte[] Clean(ReadOnlySpan<byte> file) {
        if (file.Length is < HeaderSize or > LargestFile || !file[..4].SequenceEqual("RIFF"u8) ||
            !file[8..12].SequenceEqual("WAVE"u8)) throw NotReadable();
        ReadOnlySpan<byte> format = default, data = default;
        for (var at = 12; at + 8 <= file.Length;) {
            var size = BinaryPrimitives.ReadUInt32LittleEndian(file[(at + 4)..]);
            // Some programs leave the length of the last part open.
            var part = file.Slice(at + 8, (int) Math.Min(size, (uint) (file.Length - at - 8)));
            if (file.Slice(at, 4).SequenceEqual("fmt "u8)) format = part;
            else if (file.Slice(at, 4).SequenceEqual("data"u8)) data = part;
            at += 8 + part.Length + part.Length % 2;
            if (part.Length < size) break;
        }

        if (format.Length < 16) throw NotReadable();
        int kind = BinaryPrimitives.ReadUInt16LittleEndian(format);
        // The kind stands further back when there is more to say about the format.
        if (kind == 0xFFFE && format.Length >= 26) kind = BinaryPrimitives.ReadUInt16LittleEndian(format[24..]);
        int channels = BinaryPrimitives.ReadUInt16LittleEndian(format[2..]);
        var rate = BinaryPrimitives.ReadUInt32LittleEndian(format[4..]);
        int bits = BinaryPrimitives.ReadUInt16LittleEndian(format[14..]);
        if (channels is not (1 or 2) || rate is < 8000 or > 96_000 ||
            !((kind == 1 && bits is 8 or 16 or 24 or 32) || (kind == 3 && bits == 32))) throw NotReadable();
        var step = bits / 8;
        var count = data.Length / step / channels * channels;
        if (count == 0) throw NotReadable();
        if (count / channels > MostSeconds * rate) throw new FormatException(Texts.Of("design.the_sound_is_too_long"));
        var samples = new float[count];
        for (var i = 0; i < count; i++) samples[i] = Sample(data[(i * step)..], kind, bits);
        return Write(samples, (int) rate, channels);
    }

    /// <summary>The same at a part of its volume.</summary>
    /// <param name="percent">From 0 to 100.</param>
    public static byte[] Quieter(byte[] clean, int percent) {
        var quieter = clean.ToArray();
        for (var at = HeaderSize; at + 1 < quieter.Length; at += 2) {
            var sample = quieter.AsSpan(at, 2);
            BinaryPrimitives.WriteInt16LittleEndian(
                sample, (short) (BinaryPrimitives.ReadInt16LittleEndian(sample) * percent / 100)
            );
        }

        return quieter;
    }

    /// <summary>Makes a sound out of nothing.</summary>
    /// <param name="wave">What it is at a time in seconds, from -1 to 1.</param>
    public static byte[] Make(double seconds, Func<double, double> wave) {
        var samples = new float[(int) (seconds * Rate)];
        for (var i = 0; i < samples.Length; i++) {
            var time = i / (double) Rate;
            // Begins and ends in silence, or it would crack.
            samples[i] = (float) (wave(time) * Math.Min(1, Math.Min(time, seconds - time) / 0.002));
        }

        return Write(samples, Rate, 1);
    }

    private static float Sample(ReadOnlySpan<byte> at, int kind, int bits) {
        if (kind == 3) {
            var value = BinaryPrimitives.ReadSingleLittleEndian(at);
            return float.IsFinite(value) ? Math.Clamp(value, -1, 1) : 0;
        }

        return bits switch {
            8 => (at[0] - 128) / 128f, 16 => BinaryPrimitives.ReadInt16LittleEndian(at) / 32768f,
            24 => ((at[0] << 8 | at[1] << 16 | at[2] << 24) >> 8) / 8388608f,
            _ => BinaryPrimitives.ReadInt32LittleEndian(at) / 2147483648f
        };
    }

    private static byte[] Write(float[] samples, int rate, int channels) {
        var peak = samples.Max(Math.Abs);
        var scale = peak > Loudest ? Loudest / peak : 1;
        var file = new byte[HeaderSize + samples.Length * 2];
        var span = file.AsSpan();
        "RIFF"u8.CopyTo(span);
        BinaryPrimitives.WriteInt32LittleEndian(span[4..], file.Length - 8);
        "WAVEfmt "u8.CopyTo(span[8..]);
        BinaryPrimitives.WriteInt32LittleEndian(span[16..], 16);
        BinaryPrimitives.WriteInt16LittleEndian(span[20..], 1);
        BinaryPrimitives.WriteInt16LittleEndian(span[22..], (short) channels);
        BinaryPrimitives.WriteInt32LittleEndian(span[24..], rate);
        BinaryPrimitives.WriteInt32LittleEndian(span[28..], rate * channels * 2);
        BinaryPrimitives.WriteInt16LittleEndian(span[32..], (short) (channels * 2));
        BinaryPrimitives.WriteInt16LittleEndian(span[34..], 16);
        "data"u8.CopyTo(span[36..]);
        BinaryPrimitives.WriteInt32LittleEndian(span[40..], samples.Length * 2);
        for (var i = 0; i < samples.Length; i++)
            BinaryPrimitives.WriteInt16LittleEndian(
                span[(HeaderSize + i * 2)..], (short) Math.Round(samples[i] * scale * short.MaxValue)
            );
        return file;
    }

    private static FormatException NotReadable() {
        return new FormatException(Texts.Of("design.this_sound_cannot_be_read"));
    }
}
