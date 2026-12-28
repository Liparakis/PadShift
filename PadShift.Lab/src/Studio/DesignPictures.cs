using Avalonia.Media.Imaging;
using SkiaSharp;

namespace PadShift.Lab.Studio;

/// <summary>The decoded pictures of designs, since the window is built again after every change.</summary>
/// <remarks>
///     UI thread only. The key is the path with the time it was written, so a changed file is read again. What was not
///     used since the last build goes first when there is no room. Nothing is disposed while it may still be shown.
/// </remarks>
internal sealed class DesignPictures {
    // 32 MB of memory for all of them. Each gets at most half of what is left, so that many large ones still fit.
    private const long MostPixels = 8_000_000;
    private const long FewestPixels = 40_000;
    private const int MostEntries = 60;
    private const long MostPixelsInFile = 50_000_000;
    private readonly LinkedList<(string Path, DateTime Written, Bitmap Image)> _entries = new();

    /// <param name="width">How wide it is shown at most, in pixels.</param>
    /// <returns>Null when it is no picture.</returns>
    public Bitmap? Of(string path, int width) {
        try {
            var written = File.GetLastWriteTimeUtc(path);
            var entry = _entries.FirstOrDefault(e => e.Path == path && e.Written == written);
            if (entry.Image is not null && (entry.Image.PixelSize.Width >= width || !CanBeLarger(path, entry.Image))) {
                _entries.Remove(entry);
                _entries.AddFirst(entry);
                return entry.Image;
            }

            foreach (var old in _entries.Where(e => e.Path == path).ToList()) _entries.Remove(old);
            using var codec = SKCodec.Create(path);
            if (codec is null || (long) codec.Info.Width * codec.Info.Height is <= 0 or > MostPixelsInFile) return null;
            while (_entries.Count >= MostEntries) _entries.RemoveLast();
            var most = Math.Max(FewestPixels, (MostPixels - _entries.Sum(e => PixelsOf(e.Image))) / 2);
            var fitting = (int) Math.Sqrt(most * (double) codec.Info.Width / codec.Info.Height);
            using var file = File.OpenRead(path);
            var image = Bitmap.DecodeToWidth(file, Math.Clamp(Math.Min(width, fitting), 1, codec.Info.Width));
            _entries.AddFirst((path, written, image));
            return image;
        } catch (Exception e) when (
            e is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException
        ) {
            return null;
        }
    }

    /// <summary>Lets go of all, for when the window is hidden.</summary>
    public void Clear() {
        foreach (var entry in _entries) entry.Image.Dispose();
        _entries.Clear();
    }

    // It is only read again when that makes it clearer.
    private static bool CanBeLarger(string path, Bitmap image) {
        using var codec = SKCodec.Create(path);
        return codec is not null && codec.Info.Width > image.PixelSize.Width && PixelsOf(image) < MostPixels / 8;
    }

    private static long PixelsOf(Bitmap image) {
        return (long) image.PixelSize.Width * image.PixelSize.Height;
    }
}
