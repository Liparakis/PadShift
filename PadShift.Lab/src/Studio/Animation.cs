using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace PadShift.Lab.Studio;

/// <summary>A moving picture. Only one frame is in memory, and each is made from the one before it.</summary>
/// <remarks>UI thread only.</remarks>
internal sealed class Animation : IDisposable {
    // 4 MB for each of its two pictures.
    private const int MostPixels = 1_000_000;
    private const int ShortestFrame = 40;
    private readonly SKCodec _codec;
    private readonly SKBitmap _frame;
    private readonly int[] _lengths;
    private int _at = -1;

    private Animation(SKCodec codec) {
        _codec = codec;
        _frame = new SKBitmap(
            new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Bgra8888, SKAlphaType.Premul)
        );
        _lengths = [.. codec.FrameInfo.Select(f => Math.Max(ShortestFrame, f.Duration < 20 ? 100 : f.Duration))];
        Image = new WriteableBitmap(
            new PixelSize(_frame.Width, _frame.Height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul
        );
        Next();
    }

    public WriteableBitmap Image { get; }

    /// <summary>How long the frame is shown that is up now.</summary>
    public TimeSpan Length => TimeSpan.FromMilliseconds(_lengths[_at]);

    public static bool CanPlay(string path) {
        using var file = SKCodec.Create(path);
        return IsPlayable(file);
    }

    /// <summary>Opens one, or returns null when it does not move or is too large. The file stays free to be
    /// changed.</summary>
    public static Animation? Open(string path) {
        var codec = SKCodec.Create(new MemoryStream(File.ReadAllBytes(path)));
        if (IsPlayable(codec)) return new Animation(codec);
        codec?.Dispose();
        return null;
    }

    private static bool IsPlayable(SKCodec? codec) {
        return codec is { FrameCount: > 1 } && codec.EncodedFormat == SKEncodedImageFormat.Gif &&
               (long) codec.Info.Width * codec.Info.Height is > 0 and <= MostPixels;
    }

    public void Next() {
        _at = (_at + 1) % _lengths.Length;
        // A frame that needs no other starts from nothing.
        var before = _at > 0 && _codec.FrameInfo[_at].RequiredFrame >= 0 ? _at - 1 : -1;
        if (before < 0) _frame.Erase(SKColors.Transparent);
        // Some frames cannot follow the one before. A damaged one leaves what is there.
        if (_codec.GetPixels(_frame.Info, _frame.GetPixels(), new SKCodecOptions(_at, before)) != SKCodecResult.Success)
            _codec.GetPixels(_frame.Info, _frame.GetPixels(), new SKCodecOptions(_at));
        using var target = Image.Lock();
        var row = new byte[_frame.RowBytes];
        for (var y = 0; y < _frame.Height; y++) {
            Marshal.Copy(_frame.GetPixels() + y * _frame.RowBytes, row, 0, row.Length);
            Marshal.Copy(row, 0, target.Address + y * target.RowBytes, row.Length);
        }
    }

    public void Dispose() {
        _codec.Dispose();
        _frame.Dispose();
        // What is still being drawn keeps its own hold on it.
        Image.Dispose();
    }
}
