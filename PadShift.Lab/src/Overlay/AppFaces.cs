using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using PadShift.Core.Session;
using PadShift.Platform.Windows.Desktop;

namespace PadShift.Lab.Overlay;

/// <summary>The names and icons of apps on the window wheel.</summary>
/// <remarks>
///     UI thread only. Reading one takes some milliseconds and happens on another thread, so the wheel first opens
///     without. They are kept by app until PadShift closes, because an icon that changes with an update does no harm.
/// </remarks>
internal sealed class AppFaces(Func<long, AppFace?> read) {
    // 36 KB each.
    private const int Most = 64;

    // Null while it is read, and when there is none.
    private readonly Dictionary<string, Face?> _faces = [];

    /// <summary>One more is there.</summary>
    public event Action? Changed;

    public Face? Of(OpenWindow window) {
        if (_faces.TryGetValue(window.App, out var face)) return face;
        if (_faces.Count >= Most) _faces.Clear();
        _faces[window.App] = null;
        Task.Run(() => {
                if (read(window.Id) is { } found) Dispatcher.UIThread.Post(() => Keep(window.App, found));
            }
        );
        return null;
    }

    private void Keep(string app, AppFace found) {
        var image = new WriteableBitmap(
            new PixelSize(AppFace.Size, AppFace.Size), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul
        );
        using (var target = image.Lock()) {
            const int row = AppFace.Size * 4;
            for (var y = 0; y < AppFace.Size; y++)
                Marshal.Copy(found.Pixels, y * row, target.Address + y * target.RowBytes, row);
        }

        _faces[app] = new Face(found.Name, image);
        Changed?.Invoke();
    }

    internal sealed record Face(string Name, Bitmap Icon);
}
