using System.Buffers.Binary;
using System.Text;
using PadShift.Lab.Studio;

namespace PadShift.Lab.Tests.Studio;

public sealed class SoundFileTests {
    [Theory]
    [InlineData(1, 8, 1)]
    [InlineData(1, 16, 2)]
    [InlineData(1, 24, 2)]
    [InlineData(1, 32, 1)]
    [InlineData(3, 32, 2)]
    public void TheUsualFormatsCanBeRead(int kind, int bits, int channels) {
        var clean = SoundFile.Clean(Wave(kind, bits, channels, 8000, 800));

        Assert.Equal(44 + 800 * channels * 2, clean.Length);
        Assert.Equal(channels, clean[22]);
        Assert.Equal(16, clean[34]);
    }

    [Fact]
    public void ALoudOneGetsQuieterAndAQuietOneStays() {
        Assert.InRange(PeakOf(SoundFile.Clean(Wave(1, 16, 1, 8000, 800, 1))), 16_000, 16_400);
        Assert.InRange(PeakOf(SoundFile.Clean(Wave(1, 16, 1, 8000, 800, 0.1))), 3200, 3300);
        Assert.InRange(PeakOf(SoundFile.Quieter(SoundFile.Clean(Wave(1, 16, 1, 8000, 800, 1)), 40)), 6400, 6600);
    }

    [Fact]
    public void OnlyTheSamplesAreKept() {
        var secret = "LIST"u8.ToArray().Concat(BitConverter.GetBytes(6)).Concat("secret"u8.ToArray());
        byte[] file = [.. Wave(1, 16, 1, 8000, 100), .. secret];

        Assert.DoesNotContain("secret", Encoding.Latin1.GetString(SoundFile.Clean(file)));
    }

    [Fact]
    public void WhatIsTooLongOrStrangeIsRefused() {
        Assert.NotEmpty(SoundFile.Clean(Wave(1, 16, 1, 8000, 24_000)));
        Assert.Throws<FormatException>(() => SoundFile.Clean(Wave(1, 16, 1, 8000, 24_001)));
        Assert.Throws<FormatException>(() => SoundFile.Clean(Wave(1, 16, 6, 8000, 60)));
        Assert.Throws<FormatException>(() => SoundFile.Clean(Wave(85, 16, 1, 8000, 100)));
        Assert.Throws<FormatException>(() => SoundFile.Clean(Wave(1, 16, 1, 8000, 0)));
        Assert.Throws<FormatException>(
            () => SoundFile.Clean("not a sound at all, only some text that is long enough"u8)
        );
        Assert.Throws<FormatException>(() => SoundFile.Clean(new byte[SoundFile.LargestFile + 1]));
    }

    [Fact]
    public void ABrokenFileIsReadOrRefusedAndNothingElse() {
        var random = new Random(5);
        var whole = Wave(1, 24, 2, 44_100, 400);
        for (var i = 0; i < 2000; i++) {
            var broken = whole[..random.Next(whole.Length + 1)];
            for (var n = 0; n < 4 && broken.Length > 0; n++)
                broken[random.Next(Math.Min(60, broken.Length))] = (byte) random.Next(256);
            try {
                Assert.InRange(SoundFile.Clean(broken).Length, 46, SoundFile.LargestFile);
            } catch (FormatException) {
                // Refusing it is fine.
            }
        }
    }

    [Fact]
    public void ASampleThatIsNoNumberIsSilent() {
        var file = Wave(3, 32, 1, 8000, 10);
        BinaryPrimitives.WriteSingleLittleEndian(file.AsSpan(44), float.NaN);

        Assert.Equal(0, BinaryPrimitives.ReadInt16LittleEndian(SoundFile.Clean(file).AsSpan(44)));
    }

    private static int PeakOf(byte[] clean) {
        return Enumerable.Range(0, (clean.Length - 44) / 2).Max(i =>
            Math.Abs((int) BinaryPrimitives.ReadInt16LittleEndian(clean.AsSpan(44 + i * 2))));
    }

    private static byte[] Wave(int kind, int bits, int channels, int rate, int count, double loud = 0.8) {
        var data = new MemoryStream();
        for (var i = 0; i < count * channels; i++) {
            var value = Math.Sin(i * 0.3) * loud;
            byte[] sample = kind == 3 ? BitConverter.GetBytes((float) value) : bits switch {
                8 => [(byte) (128 + value * 127)], 16 => BitConverter.GetBytes((short) (value * 32767)),
                24 => BitConverter.GetBytes((int) (value * 8388607))[..3],
                _ => BitConverter.GetBytes((int) (value * int.MaxValue))
            };
            data.Write(sample);
        }

        var step = bits / 8 * channels;
        return [
            .. "RIFF"u8, .. BitConverter.GetBytes((int) data.Length + 36), .. "WAVEfmt "u8, .. BitConverter.GetBytes(16),
            .. BitConverter.GetBytes((short) kind), .. BitConverter.GetBytes((short) channels),
            .. BitConverter.GetBytes(rate), .. BitConverter.GetBytes(rate * step), .. BitConverter.GetBytes((short) step),
            .. BitConverter.GetBytes((short) bits), .. "data"u8, .. BitConverter.GetBytes((int) data.Length),
            .. data.ToArray()
        ];
    }
}
