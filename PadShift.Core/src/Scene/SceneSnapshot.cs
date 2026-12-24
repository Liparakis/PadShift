using System.Collections.Immutable;
using System.Numerics;
using PadShift.Core.Discovery;
using PadShift.Core.Geometry;

namespace PadShift.Core.Scene;

/// <summary>An interactive element. The ID is only stable while its window is open.</summary>
/// <param name="Visible">The largest part not covered by other windows.</param>
/// <param name="Name">Shown in the developer view. Never written to disk.</param>
public sealed record Target(string Id, long WindowId, PixelRect Bounds, PixelRect Visible, string Kind, string Name)
{
    /// <summary>The list row whose hover bar this belongs to. Apps report such a bar all the time but show it only over its row.</summary>
    public PixelRect? HoverRow { get; init; }

    /// <summary>False for a part of a hover bar that is hidden while the pointer is here.</summary>
    public bool IsShownAt(Vector2 pointer) => HoverRow is not { } row || row.Contains(pointer) || Visible.Contains(pointer);
}

/// <summary>
/// A visible top-level window. A suspect window has changed since it was read, so its targets may
/// have moved.
/// </summary>
/// <param name="GroupId">Shared by a window and its own menus and dialogs.</param>
public sealed record SceneWindow(
    long Id,
    long GroupId,
    string AppKey,
    PixelRect Bounds,
    ImmutableArray<PixelRect> VisibleRegions,
    bool IsActive)
{
    public ImmutableArray<Target> Targets { get; init; } = [];
    public DiscoveryLevel Level { get; init; } = DiscoveryLevel.Full;
    public bool IsRead { get; init; }
    public bool IsSuspect { get; init; }
    /// <summary>False for windows that cannot be moved, such as the taskbar, the desktop, and menus.</summary>
    public bool HasTitleBar { get; init; }
}

/// <summary>
/// An immutable picture of the desktop, front window first. Navigation reads the latest one and
/// never waits for a newer one.
/// </summary>
/// <param name="CapturedAt">Session clock, in seconds.</param>
public sealed record SceneSnapshot(long Generation, double CapturedAt, ImmutableArray<SceneWindow> Windows)
{
    public static SceneSnapshot Empty { get; } = new(0, 0, []);

    public SceneWindow? Find(long windowId)
    {
        foreach (var window in Windows)
        {
            if (window.Id == windowId) return window;
        }

        return null;
    }

    /// <summary>The front window whose visible part contains the point.</summary>
    public SceneWindow? WindowAt(Vector2 point)
    {
        foreach (var window in Windows)
        {
            if (window.Bounds.Contains(point)) return window;
        }

        return null;
    }

    public Target? FindTarget(string id)
    {
        foreach (var window in Windows)
        {
            foreach (var target in window.Targets)
            {
                if (target.Id == id) return target;
            }
        }

        return null;
    }
}
