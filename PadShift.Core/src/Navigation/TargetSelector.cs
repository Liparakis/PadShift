using System.Collections.Immutable;
using System.Numerics;
using PadShift.Core.Geometry;
using PadShift.Core.Input;
using PadShift.Core.Scene;
using PadShift.Core.Settings;

namespace PadShift.Core.Navigation;

/// <summary>A scored target. Lower is better. The parts explain the total in the developer view.</summary>
public readonly record struct Candidate(Target Target, double Score, double Distance, double Alignment, double Bonus);

/// <summary>The outcome of a choice, with the best alternatives first.</summary>
public sealed record Selection(Target? Chosen, ImmutableArray<Candidate> Candidates, string Reason) {
    public static Selection None(string reason) {
        return new Selection(null, [], reason);
    }
}

/// <summary>Chooses targets. Pure functions: the same scene and input always give the same answer.</summary>
public static class TargetSelector {
    private const int KeptCandidates = 8;

    // Center offsets count for a tenth of edge gaps. They only separate otherwise equal targets.
    private const double CenterShare = 0.1;

    // Something the pointer is moving away from has to be this much closer than what lies ahead.
    private const double BehindPenalty = 4;

    // The cosine of the widest angle at which a target still lies ahead: 45 degrees.
    private const float AheadCosine = 0.707f;

    /// <summary>Picks the next target in a D-pad direction.</summary>
    /// <param name="origin">The current target, or a small rectangle around the pointer.</param>
    public static Selection Jump(
        IEnumerable<Target> targets,
        PixelRect origin,
        string? currentId,
        Direction direction,
        LabSettings settings
    ) {
        var candidates = new List<Candidate>();
        var forward = direction.ToVector();
        var horizontal = forward.X != 0;
        var maximumTangent = Math.Tan(settings.JumpConeDegrees * Math.PI / 180);

        foreach (var target in targets) {
            if (target.Id == currentId) continue;
            var box = target.Visible;
            var offset = box.Center - origin.Center;
            var ahead = Vector2.Dot(offset, forward);
            if (ahead <= 1) continue;

            // Gap between facing edges, so a wide neighbor is as near as a narrow one.
            var gap = Math.Max(
                0, direction switch {
                    Direction.Up => origin.Top - box.Bottom,
                    Direction.Down => box.Top - origin.Bottom,
                    Direction.Left => origin.Left - box.Right,
                    _ => box.Left - origin.Right
                }
            );
            var (fromLow, fromHigh, toLow, toHigh) = horizontal
                ? (origin.Top, origin.Bottom, box.Top, box.Bottom)
                : (origin.Left, origin.Right, box.Left, box.Right);
            var sideGap = Math.Max(0, Math.Max(fromLow, toLow) - Math.Min(fromHigh, toHigh));
            var shared = Math.Max(0, Math.Min(fromHigh, toHigh) - Math.Max(fromLow, toLow));

            // Overlapping rows or columns always qualify, whatever the angle between centers.
            if (shared == 0 && sideGap > ahead * maximumTangent) continue;

            var overlap = shared / (double) Math.Max(1, Math.Min(fromHigh - fromLow, toHigh - toLow));
            var sideways = Math.Abs(horizontal ? offset.Y : offset.X);
            var distance = settings.JumpDistanceWeight * (gap + ahead * CenterShare);
            var alignment = settings.JumpAlignmentWeight * (sideGap + sideways * CenterShare);
            var bonus = (distance + alignment) * settings.JumpOverlapWeight * overlap;
            candidates.Add(new Candidate(target, distance + alignment - bonus, distance, alignment, bonus));
        }

        return Choose(candidates, Texts.Of("jump.nothing_further." + direction.ToString().ToLowerInvariant()));
    }

    /// <summary>The target under or nearest a point, within a radius. The smallest wins when several contain it.</summary>
    /// <param name="heading">Which way the point is moving, if known. What it has just left counts as farther away.</param>
    public static Target? Nearest(List<Target> targets, Vector2 point, double radius, Vector2 heading = default) {
        Target? best = null;
        var bestDistance = radius;
        var bestArea = long.MaxValue;
        foreach (var target in targets) {
            var way = target.Visible.Clamp(point) - point;
            var distance = way.Length() * (Vector2.Dot(way, heading) < 0 ? BehindPenalty : 1);
            var area = target.Visible.Area;
            if (distance > bestDistance || (distance == bestDistance && area >= bestArea)) continue;
            (best, bestDistance, bestArea) = (target, distance, area);
        }

        return best;
    }

    /// <summary>The nearest target in a free direction, within a radius.</summary>
    public static Target? Ahead(
        List<Target> targets,
        Vector2 point,
        Vector2 direction,
        double radius,
        string currentId
    ) {
        Target? best = null;
        var lowest = double.PositiveInfinity;
        foreach (var target in targets) {
            var way = target.Visible.Clamp(point + direction * Vector2.Dot(target.Visible.Center - point, direction)) -
                      point;
            var distance = Vector2.Distance(target.Visible.Clamp(point), point);
            var along = Vector2.Dot(way, direction) / Math.Max(1, way.Length());
            if (target.Id == currentId || target.Visible.Contains(point) || distance > radius || along < AheadCosine ||
                distance / along >= lowest) continue;
            (best, lowest) = (target, distance / along);
        }

        return best;
    }

    private static Selection Choose(List<Candidate> candidates, string emptyReason) {
        if (candidates.Count == 0) return Selection.None(emptyReason);

        // Ties resolve by position and then ID, so the choice never depends on discovery order.
        candidates.Sort((a, b) => {
                var order = a.Score.CompareTo(b.Score);
                if (order == 0) order = a.Target.Visible.Top.CompareTo(b.Target.Visible.Top);
                if (order == 0) order = a.Target.Visible.Left.CompareTo(b.Target.Visible.Left);
                return order != 0 ? order : string.CompareOrdinal(a.Target.Id, b.Target.Id);
            }
        );
        var reason = candidates.Count == 1
            ? "Only candidate"
            : $"Lowest score: {candidates[0].Score:F0} against {candidates[1].Score:F0}";
        return new Selection(candidates[0].Target, [.. candidates.Take(KeptCandidates)], reason);
    }
}
