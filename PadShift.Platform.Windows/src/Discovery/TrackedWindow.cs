using System.Collections.Immutable;
using System.Numerics;
using Interop.UIAutomationClient;
using PadShift.Core.Discovery;
using PadShift.Core.Geometry;
using PadShift.Core.Scene;

namespace PadShift.Platform.Windows.Discovery;

/// <param name="ParentId">Used to tell a target's own label from something that covers it.</param>
internal sealed record TargetHandle(IUIAutomationElement Element, string ParentId);

/// <summary>What discovery knows about one window. Used only by the worker, apart from the marks.</summary>
internal sealed class TrackedWindow(CatalogWindow info) {
    // Two elements this close together are one target to the user, such as a list item and its link.
    private const int SameBounds = 6;

    // Something covering most of the window is a surface and not a target.
    private const double LargestTargetShare = 0.6;

    // Browser-based apps report their whole title bar as clickable. It is there to move the window.
    private const int TallestTitleBar = 60;
    private const double TitleBarShare = 0.3;

    private const int HoverBarRise = 3;

    // An item as wide as its row, such as a server in Discord, is the row itself and always there.
    private const double HoverBarShare = 0.5;

    public CatalogWindow Info { get; set; } = info;
    public DirtyRegions Dirty { get; } = new();
    public EventRateGuard Rate { get; } = new();
    public UiaNode? Root { get; set; }
    public ChangeListener? Listener { get; set; }
    public IUIAutomationElement? ListenedRoot { get; set; }
    public DiscoveryLevel Level { get; set; }
    public ImmutableArray<Target> Targets { get; private set; } = [];

    /// <summary>What a click check needs for each target. Replaced, never changed, so any thread may read it.</summary>
    public IReadOnlyDictionary<string, TargetHandle> Handles { get; private set; } =
        new Dictionary<string, TargetHandle>();

    public int FollowUps { get; set; }
    public bool IsRead { get; set; }
    public int Failures { get; set; }
    public double RetryAt { get; set; }
    public double LastRead { get; set; }
    public double LastFollowed { get; set; }
    public double LastMoved { get; set; } = double.NegativeInfinity;

    /// <summary>Pointer position of the last partial read.</summary>
    public Vector2 ReadAround { get; set; }

    public void RebuildTargets() {
        var targets = new List<Target>();
        var handles = new Dictionary<string, TargetHandle>();
        if (Root is not null) Collect(Root, "", null, null, null, targets, handles);
        Targets = [.. targets];
        Handles = handles;
    }

    /// <summary>Takes over a new position. Contents move along, so the app does not have to be asked again.</summary>
    /// <returns>True when parts came into view that were hidden before.</returns>
    public bool MoveTo(CatalogWindow info) {
        var (dx, dy) = (info.Bounds.Left - Info.Bounds.Left, info.Bounds.Top - Info.Bounds.Top);
        var sameView = Info.Visible.Select(part => part.Offset(dx, dy)).SequenceEqual(info.Visible);
        Root?.Shift(dx, dy);
        ReadAround += new Vector2(dx, dy);
        Info = info;
        RebuildTargets();
        return !sameView;
    }

    public void Forget() {
        Root = null;
        RebuildTargets();
        IsRead = false;
        Failures = 0;
        RetryAt = 0;
    }

    public SceneWindow ToScene() {
        return new SceneWindow(Info.Handle, Info.Group, Info.App, Info.Bounds, Info.Visible, Info.IsActive) {
            Targets = Targets,
            Level = Level,
            IsRead = IsRead,
            IsSuspect = Dirty.Count > 0,
            HasTitleBar = Info.HasTitleBar
        };
    }

    private bool IsTitleBar(PixelRect bounds) {
        return Info.HasTitleBar &&
               bounds.Bottom <= Info.Bounds.Top + TallestTitleBar &&
               bounds.Width > Info.Bounds.Width * TitleBarShare;
    }

    private void Collect(
        UiaNode node,
        string parent,
        PixelRect? enclosingTarget,
        int? pageStart,
        PixelRect? row,
        List<Target> targets,
        Dictionary<string, TargetHandle> handles
    ) {
        var bounds = node.Bounds;
        if (node.Type == UiaElements.ListItem) row = bounds;
        if (node.Type == UiaElements.Document) pageStart ??= targets.Count;

        // Everything the page lists before an open dialog lies behind it. Menus the dialog opens come after it.
        if (node.IsModal && !node.IsOffscreen && !bounds.Intersect(Info.Bounds).IsEmpty && pageStart is { } start) {
            foreach (var behind in targets.Skip(start)) handles.Remove(behind.Id);
            targets.RemoveRange(start, targets.Count - start);
        }

        if (node.IsTarget && !node.IsOffscreen && !(enclosingTarget is { } outer && outer.IsNear(bounds, SameBounds)) &&
            bounds.Area < Info.Bounds.Area * LargestTargetShare &&
            // A clickable area around other targets adds nothing a user could aim at.
            !(node.Type == UiaElements.Group && (node.ContainsTarget || IsTitleBar(bounds))) &&
            VisibilityMap.VisiblePart(bounds, Info.Visible) is { } visible && handles.TryAdd(
                node.Id, new TargetHandle(node.Element, parent)
            )) {
            targets.Add(
                new Target(node.Id, Info.Handle, bounds, visible, UiaElements.TypeName(node.Type), node.Name) {
                    // Buttons shown only over a row, such as Discord's message actions, stick out above it. Nothing
                    // else tells them apart.
                    HoverRow = node.IsLeaf && row is { } over && over.Top - bounds.Top >= HoverBarRise &&
                               bounds.Width < over.Width * HoverBarShare
                        ? row
                        : null
                }
            );
            enclosingTarget = bounds;
        }

        foreach (var child in node.Children) Collect(child, node.Id, enclosingTarget, pageStart, row, targets, handles);
    }
}
