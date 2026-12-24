using System.Collections.Immutable;
using PadShift.Core.Geometry;

namespace PadShift.Core.Scene;

/// <summary>Works out which parts of each window can be seen, from the stacking order.</summary>
public static class VisibilityMap
{
    // Targets with less than this showing are not worth navigating to.
    private const int MinimumVisiblePixels = 4;

    /// <param name="frontToBack">Window rectangles, front window first.</param>
    public static ImmutableArray<ImmutableArray<PixelRect>> Compute(IReadOnlyList<PixelRect> frontToBack)
    {
        var result = ImmutableArray.CreateBuilder<ImmutableArray<PixelRect>>(frontToBack.Count);
        for (var i = 0; i < frontToBack.Count; i++)
        {
            var parts = new List<PixelRect>();
            if (!frontToBack[i].IsEmpty) parts.Add(frontToBack[i]);
            for (var cover = 0; cover < i && parts.Count > 0; cover++)
            {
                var remaining = new List<PixelRect>(parts.Count + 2);
                foreach (var part in parts) part.SubtractInto(frontToBack[cover], remaining);
                parts = remaining;
            }

            result.Add([.. parts]);
        }

        return result.MoveToImmutable();
    }

    /// <summary>The largest visible part of an element, or null when it is effectively hidden.</summary>
    public static PixelRect? VisiblePart(PixelRect bounds, ImmutableArray<PixelRect> regions)
    {
        PixelRect best = default;
        foreach (var region in regions)
        {
            var part = bounds.Intersect(region);
            if (part.Area > best.Area) best = part;
        }

        return best.Width >= MinimumVisiblePixels && best.Height >= MinimumVisiblePixels ? best : null;
    }
}
