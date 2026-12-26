using System.Runtime.InteropServices;
using Interop.UIAutomationClient;
using PadShift.Core.Geometry;

namespace PadShift.Platform.Windows.Discovery;

/// <summary>
/// Reads one window's interface in many small requests, visible parts only.
/// </summary>
/// <remarks>
/// A single request for a whole window, or for all children of a long list, freezes the app until it
/// is answered. Children are therefore read one at a time until a container is known to be small.
/// See docs/DISCOVERY.md for the measurements. Worker thread only.
/// </remarks>
internal sealed class WindowReader
{
    // Longer containers are read from the visible part outward.
    private const int ShortContainer = 48;
    // Containers with at most this many children are read in one request the next time. The desktop's 40
    // icons in one request mostly took 30 ms but once 350. One by one, the longest request took 5.
    private const int SmallContainer = 16;
    private const int LongestVisibleRun = 300;
    private const int HiddenRunEnd = 12;
    private const int MaximumDepth = 60;
    private const int MaximumNodes = 4000;
    private const int MaximumNearNodes = 150;
    private const int NearRadius = 350;
    private const int GridStep = 90;
    private const int GridReach = 2;
    // Rows are lower than the grid is wide, so the ones beside the pointer are asked for by name.
    private const int RowReach = 6;
    private const int RowClimb = 3;
    private const int MaximumClimb = 25;

    private readonly IUIAutomation _automation;
    private readonly IUIAutomationCacheRequest _request;
    private readonly IUIAutomationTreeWalker _walker;
    private readonly ReadPacer _pacer;
    private PixelRect _area;
    private int _nodesLeft;
    private readonly HashSet<string> _small = [];

    public WindowReader(IUIAutomation automation, IUIAutomationCacheRequest request, ReadPacer pacer)
    {
        _automation = automation;
        _request = request;
        _walker = automation.ControlViewWalker;
        _pacer = pacer;
    }

    /// <summary>Reads everything visible in the window.</summary>
    /// <param name="previous">The last result, which tells which containers are small.</param>
    public UiaNode ReadAll(nint window, PixelRect visible, UiaNode? previous)
    {
        RememberSmall(previous);
        _area = visible;
        _nodesLeft = MaximumNodes;
        var root = ReadRoot(window);
        ReadChildren(root, 0);
        return root;
    }

    /// <summary>Reads only elements that reach into the area around the pointer.</summary>
    public UiaNode ReadNear(nint window, PixelRect visible, UiaNode? previous, int x, int y)
    {
        RememberSmall(previous);
        _area = visible.Intersect(new PixelRect(x - NearRadius, y - NearRadius, x + NearRadius, y + NearRadius));
        _nodesLeft = MaximumNearNodes;
        var root = ReadRoot(window);
        ReadChildren(root, 0);
        return root;
    }

    /// <summary>Looks up a few points around the pointer, and the rows next to it. Reads nothing else of the app's interface.</summary>
    public UiaNode ReadPoints(nint window, PixelRect visible, int x, int y)
    {
        var root = ReadRoot(window);
        var found = new Dictionary<string, UiaNode>();
        for (var row = -GridReach; row <= GridReach; row++)
        {
            for (var column = -GridReach; column <= GridReach; column++)
            {
                var (px, py) = (x + column * GridStep, y + row * GridStep);
                if (!visible.Contains(new(px, py)) || HitTest(px, py) is not { } hit) continue;
                found.TryAdd(hit.Id, hit);
            }
        }

        _area = visible;
        ReadRowsAround(x, y, found);
        root.Children = [.. found.Values];
        return root;
    }

    // Without this, the D-pad would jump from grid point to grid point and skip the rows between them.
    private void ReadRowsAround(int x, int y, Dictionary<string, UiaNode> found)
    {
        try
        {
            var row = _pacer.Call(() => _automation.ElementFromPointBuildCache(new tagPOINT { x = x, y = y }, _request));
            for (var step = 0; row is not null && !UiaElements.IsRow(row.CachedControlType); step++)
            {
                if (step == RowClimb) return;
                var current = row;
                row = _pacer.Call(() => _walker.GetParentElementBuildCache(current, _request));
            }

            if (row is null) return;
            var node = UiaElements.Copy(row);
            found.TryAdd(node.Id, node);
            Walk(row, e => _walker.GetNextSiblingElementBuildCache(e, _request), found, RowReach);
            Walk(row, e => _walker.GetPreviousSiblingElementBuildCache(e, _request), found, RowReach);
        }
        catch (COMException)
        {
            // The grid alone still works.
        }
    }

    /// <summary>Reads one part again and leaves the rest of the window untouched.</summary>
    public void ReadAgain(UiaNode node, PixelRect visible)
    {
        _area = visible;
        _nodesLeft = MaximumNodes;
        RememberSmall(node);

        // This is the part that changed, so it may hold thousands of items by now.
        _small.Remove(node.Id);
        var before = (node.Children, node.HasMoreChildren);
        try
        {
            ReadChildren(node, 0);
        }
        catch
        {
            (node.Children, node.HasMoreChildren) = before;
            throw;
        }
    }

    /// <summary>Asks where one element is now. Null when it is gone or hidden.</summary>
    public PixelRect? Locate(UiaNode node)
    {
        var now = UiaElements.Copy(_pacer.Call(() => node.Element.BuildUpdatedCache(_request)));
        return now.IsOffscreen || now.Bounds.IsEmpty ? null : now.Bounds;
    }

    /// <summary>The part to read again for a change in an element that is not known yet, such as a dialog that just opened.</summary>
    /// <returns>Null when nothing above it is known. <paramref name="isGone"/> is then true if the element no longer exists.</returns>
    public UiaNode? KnownPartAround(UiaNode root, IUIAutomationElement sender, out bool isGone)
    {
        isGone = false;
        try
        {
            IUIAutomationElement? above = sender;
            for (var step = 0; step < MaximumClimb; step++)
            {
                var current = above;
                above = _pacer.Call(() => _walker.GetParentElementBuildCache(current, _request));
                if (above is null) return null;
                if (root.Find(UiaElements.IdOf(above)) is not { } known) continue;

                // What was hidden before may be showing now. Only its parent's read tells.
                while (known.IsOffscreen && root.ParentOf(known) is { } parent) known = parent;
                return known;
            }
        }
        catch (COMException)
        {
            isGone = true;
        }

        return null;
    }

    private void RememberSmall(UiaNode? previous)
    {
        _small.Clear();
        if (previous is not null) Add(previous);

        void Add(UiaNode node)
        {
            if (!node.HasMoreChildren && node.Children.Count is > 0 and <= SmallContainer) _small.Add(node.Id);
            foreach (var child in node.Children) Add(child);
        }
    }

    private UiaNode ReadRoot(nint window) =>
        UiaElements.Copy(_pacer.Call(() => _automation.ElementFromHandleBuildCache(window, _request)));

    private void ReadChildren(UiaNode node, int depth)
    {
        if (node.IsLeaf || depth > MaximumDepth) return;
        var element = node.Element;
        var isLong = false;
        var children = _small.Contains(node.Id) ? ReadTogether(element) : ReadOneByOne(node, element, out isLong);

        // Set together, since a read that ends early must not leave a long list looking complete.
        (node.Children, node.HasMoreChildren) = (children, isLong);
        foreach (var child in children)
        {
            if (--_nodesLeft <= 0) return;
            if (IsWorthReading(child)) ReadChildren(child, depth + 1);
        }
    }

    // Menus and lists can extend past their parent, so each element is judged by its own bounds.
    // Some apps report empty bounds for a container whose children are visible.
    private bool IsWorthReading(UiaNode node) =>
        !node.IsOffscreen && (node.Bounds.IsEmpty || !node.Bounds.Intersect(_area).IsEmpty);

    private List<UiaNode> ReadTogether(IUIAutomationElement parent)
    {
        var found = _pacer.Call(() => parent.FindAllBuildCache(TreeScope.TreeScope_Children, _automation.ControlViewCondition, _request));
        var nodes = new List<UiaNode>();
        for (var i = 0; found is not null && i < found.Length; i++) nodes.Add(UiaElements.Copy(found.GetElement(i)));
        return nodes;
    }

    private List<UiaNode> ReadOneByOne(UiaNode node, IUIAutomationElement parent, out bool isLong)
    {
        isLong = false;
        var nodes = new List<UiaNode>();
        var next = _pacer.Call(() => _walker.GetFirstChildElementBuildCache(parent, _request));
        while (next is not null)
        {
            nodes.Add(UiaElements.Copy(next));
            isLong = nodes.Count > ShortContainer;
            if (isLong) return ReadVisibleRun(node, nodes);
            var current = next;
            next = _pacer.Call(() => _walker.GetNextSiblingElementBuildCache(current, _request));
        }

        return nodes;
    }

    /// <summary>
    /// For a long list: finds an item that is on screen, then walks outward from it until the items
    /// leave the screen. The cost depends on what is visible and not on the length of the list.
    /// </summary>
    private List<UiaNode> ReadVisibleRun(UiaNode container, List<UiaNode> first)
    {
        var nodes = first.Where(IsWorthReading).ToDictionary(n => n.Id);
        if (FindVisibleChild(container) is { } start)
        {
            var origin = UiaElements.Copy(start);
            nodes.TryAdd(origin.Id, origin);
            Walk(start, e => _walker.GetNextSiblingElementBuildCache(e, _request), nodes);
            Walk(start, e => _walker.GetPreviousSiblingElementBuildCache(e, _request), nodes);
        }
        else
        {
            Walk(_pacer.Call(() => _walker.GetFirstChildElementBuildCache(container.Element, _request)),
                e => _walker.GetNextSiblingElementBuildCache(e, _request), nodes);
        }

        // A list that scrolls during the read can seem empty. Its last items are closer to the truth.
        return nodes.Count > 0 ? [.. nodes.Values] : container.Children;
    }

    private void Walk(IUIAutomationElement? from, Func<IUIAutomationElement, IUIAutomationElement?> step, Dictionary<string, UiaNode> nodes, int most = LongestVisibleRun)
    {
        var hidden = 0;
        for (var count = 0; from is not null && count < most && hidden < HiddenRunEnd; count++)
        {
            var current = from;
            from = _pacer.Call(() => step(current));
            if (from is null) return;
            var node = UiaElements.Copy(from);
            if (IsWorthReading(node))
            {
                hidden = 0;
                nodes.TryAdd(node.Id, node);
            }
            else hidden++;
        }
    }

    private IUIAutomationElement? FindVisibleChild(UiaNode container)
    {
        var shown = container.Bounds.Intersect(_area);
        if (shown.IsEmpty) return null;
        var middle = shown.Center;
        var hit = _pacer.Call(() => _automation.ElementFromPointBuildCache(new tagPOINT { x = (int)middle.X, y = (int)middle.Y }, _request));
        for (var depth = 0; hit is not null && depth < 20; depth++)
        {
            var current = hit;
            var parent = _pacer.Call(() => _walker.GetParentElementBuildCache(current, _request));
            if (parent is null) return null;
            if (UiaElements.IdOf(parent) == container.Id) return hit;
            hit = parent;
        }

        return null;
    }

    private UiaNode? HitTest(int x, int y)
    {
        try
        {
            var hit = _pacer.Call(() => _automation.ElementFromPointBuildCache(new tagPOINT { x = x, y = y }, _request));
            for (var depth = 0; hit is not null && depth < 3; depth++)
            {
                var node = UiaElements.Copy(hit);
                if (node.IsTarget) return node;
                var current = hit;
                hit = _pacer.Call(() => _walker.GetParentElementBuildCache(current, _request));
            }
        }
        catch (COMException)
        {
            // Nothing readable at this point. The other points can still work.
        }

        return null;
    }
}
