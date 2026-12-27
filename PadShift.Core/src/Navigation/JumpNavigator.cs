using System.Collections.Immutable;
using System.Numerics;
using PadShift.Core.Discovery;
using PadShift.Core.Geometry;
using PadShift.Core.Input;
using PadShift.Core.Scene;
using PadShift.Core.Settings;

namespace PadShift.Core.Navigation;

public enum JumpOutcome {
    /// <summary>A target was chosen.</summary>
    Moved,

    /// <summary>The window is still being read. Ask again shortly.</summary>
    Waiting,

    /// <summary>The last target in this direction. Another press crosses to the next window.</summary>
    AtEdge,

    /// <summary>The window offers no targets, so plain arrow keys are the better choice.</summary>
    NoTargets
}

public readonly record struct Jump(JumpOutcome Outcome, Selection Selection);

/// <summary>
///     D-pad navigation between targets. Stays inside the current window until a second press at its
///     edge. The opposite direction returns to the previous target.
/// </summary>
public sealed class JumpNavigator {
    /// <summary>Starts the ID of a stand-in target for a window that has not been read yet.</summary>
    public const string WindowPrefix = "window:";

    // Origin used when the pointer is not on a target.
    private const int PointerHalfSize = 4;

    // Items of one list line up this closely.
    private const int ListTolerance = 6;
    private Direction? _edge;

    private (string From, string To, Direction Direction)? _last;

    /// <param name="current">The target the pointer rests on after a previous jump, if any.</param>
    /// <param name="isFirst">False for repeats of a held direction, which never leave the window.</param>
    public Jump Press(
        SceneSnapshot scene,
        Vector2 pointer,
        Target? current,
        Direction direction,
        bool isFirst,
        LabSettings settings
    ) {
        var window = scene.WindowAt(pointer);
        if (window is null) {
            return new Jump(
                JumpOutcome.Waiting, Selection.None(Texts.Of("jump_navigator.no_window_under_the_pointer"))
            );
        }

        if (window.Level == DiscoveryLevel.Off) {
            return new Jump(
                JumpOutcome.NoTargets,
                Selection.None(Texts.Of("jump_navigator.is_too_slow_to_read", window.AppKey.Split('/')[0]))
            );
        }

        var group = GroupTargets(scene, window.GroupId, pointer, out var isRead);
        if (!isRead) return new Jump(JumpOutcome.Waiting, Selection.None(Texts.Of("jump_navigator.reading_targets")));
        if (group.Count == 0)
            return new Jump(JumpOutcome.NoTargets, Selection.None(Texts.Of("jump_navigator.no_targets_found_here")));

        if (_last is { } last && current?.Id == last.To && direction == last.Direction.Opposite() &&
            group.Find(t => t.Id == last.From) is { } previous) {
            return Accept(
                new Selection(previous, [], Texts.Of("jump_navigator.back_to_the_previous_target")), current, direction
            );
        }

        var origin = current?.Visible ?? AroundPointer(pointer);
        var selection = TargetSelector.Jump(group, origin, current?.Id, direction, settings);
        if (selection.Chosen is { } chosen) {
            if (Between(scene, window.GroupId, origin, chosen.Visible, direction) is { } inTheWay &&
                Enter([inTheWay], origin, direction, settings) is { Chosen: not null } entered) {
                return Accept(
                    entered with { Reason = Texts.Of("jump_navigator.stopped_at_the_window_in") }, null, direction
                );
            }

            if (current is null || (isFirst && _edge == direction) ||
                !LeavesList(group, origin, chosen.Visible, direction)) return Accept(selection, current, direction);
            if (isFirst) _edge = direction;
            return new Jump(
                JumpOutcome.AtEdge,
                selection with { Chosen = null, Reason = Texts.Of("jump_navigator.end_of_the_list_press") }
            );
        }

        if (!isFirst || _edge != direction) {
            if (isFirst) _edge = direction;
            return new Jump(
                JumpOutcome.AtEdge, selection with { Reason = Texts.Of("jump_navigator.edge_of_the_window_press") }
            );
        }

        _edge = null;
        return Cross(scene, window.GroupId, origin, direction, settings);
    }

    // Going up or down a list must not end up beside it, also when its next item is not read yet.
    private static bool LeavesList(List<Target> group, PixelRect origin, PixelRect chosen, Direction direction) {
        if (direction is Direction.Left or Direction.Right ||
            (chosen.Left < origin.Right && chosen.Right > origin.Left)) return false;
        return group.Exists(t => t.Visible is var box && Math.Abs(box.Left - origin.Left) <= ListTolerance &&
                                 Math.Abs(box.Right - origin.Right) <= ListTolerance &&
                                 (direction == Direction.Up
                                     ? box.Top - origin.Bottom
                                     : origin.Top - box.Bottom) is var gap && gap >= -ListTolerance &&
                                 gap <= origin.Height
        );
    }

    public void Reset() {
        _last = null;
        _edge = null;
    }

    /// <summary>The targets of a window with its menus and dialogs, without those hidden while the pointer is at this place.</summary>
    public static List<Target> GroupTargets(SceneSnapshot scene, long groupId, Vector2 pointer, out bool isRead) {
        var targets = new List<Target>();
        isRead = GroupTargets(scene, groupId, pointer, targets);
        return targets;
    }

    /// <summary>The same into a list that is used again, for what looks on every reading.</summary>
    /// <returns>Whether any of these windows was read.</returns>
    internal static bool GroupTargets(SceneSnapshot scene, long groupId, Vector2 pointer, List<Target> targets) {
        targets.Clear();
        var isRead = false;
        foreach (var window in scene.Windows) {
            if (window.GroupId != groupId) continue;
            isRead |= window.IsRead;
            foreach (var target in window.Targets) {
                if (target.IsShownAt(pointer)) targets.Add(target);
            }
        }

        return isRead;
    }

    private Jump Accept(Selection selection, Target? from, Direction direction) {
        _edge = null;
        _last = from is null ? null : (from.Id, selection.Chosen!.Id, direction);
        return new Jump(JumpOutcome.Moved, selection);
    }

    private Jump Cross(SceneSnapshot scene, long groupId, PixelRect origin, Direction direction, LabSettings settings) {
        var selection = Enter(scene.Windows.Where(w => w.GroupId != groupId), origin, direction, settings);
        return selection.Chosen is null
            ? new Jump(
                JumpOutcome.AtEdge, selection with { Reason = Texts.Of("jump_navigator.no_window_in_that_direction") }
            )
            : Accept(
                selection with { Reason = Texts.Of("jump_navigator.crossed_to_the_next_window") }, null, direction
            );
    }

    // The next window may not have been read yet. Landing on the window itself moves the pointer
    // there, which makes discovery read it and lets the next press find its targets.
    private static Selection Enter(
        IEnumerable<SceneWindow> windows,
        PixelRect origin,
        Direction direction,
        LabSettings settings
    ) {
        var neighbors = new List<Target>();
        foreach (var window in windows) {
            if (window.Targets.Length > 0) neighbors.AddRange(window.Targets.Where(t => t.HoverRow is null));
            else if (Largest(window.VisibleRegions) is { } region) {
                neighbors.Add(
                    new Target($"{WindowPrefix}{window.Id}", window.Id, window.Bounds, region, "Window", window.AppKey)
                );
            }
        }

        return TargetSelector.Jump(neighbors, origin, null, direction, settings);
    }

    // A window that lies over the way from one item to the next, such as from one side of the desktop to the other.
    private static SceneWindow? Between(
        SceneSnapshot scene,
        long groupId,
        PixelRect from,
        PixelRect to,
        Direction direction
    ) {
        var way = direction switch {
            Direction.Up => new PixelRect(from.Left, to.Bottom, from.Right, from.Top),
            Direction.Down => new PixelRect(from.Left, from.Bottom, from.Right, to.Top),
            Direction.Left => new PixelRect(to.Right, from.Top, from.Left, from.Bottom),
            _ => new PixelRect(from.Right, from.Top, to.Left, from.Bottom)
        };
        if (way.IsEmpty) return null;
        return scene.Windows.Where(w => w.GroupId != groupId && w.VisibleRegions.Any(r => IsAcross(r.Intersect(way))))
                    .MinBy(w => w.VisibleRegions.Select(r => r.Intersect(way)).Where(IsAcross).Min(r =>
                            direction switch {
                                Direction.Up => way.Bottom - r.Bottom,
                                Direction.Down => r.Top - way.Top,
                                Direction.Left => way.Right - r.Right,
                                _ => r.Left - way.Left
                            }
                        )
                    );

        // Less than half of the item's own size is only a corner that sticks in.
        bool IsAcross(PixelRect part) {
            return !part.IsEmpty && (direction is Direction.Up or Direction.Down
                ? part.Width * 2 >= way.Width
                : part.Height * 2 >= way.Height);
        }
    }

    private static PixelRect? Largest(ImmutableArray<PixelRect> regions) {
        PixelRect best = default;
        foreach (var region in regions) {
            if (region.Area > best.Area) best = region;
        }

        return best.IsEmpty ? null : best;
    }

    private static PixelRect AroundPointer(Vector2 pointer) {
        return new PixelRect(
            (int) pointer.X - PointerHalfSize, (int) pointer.Y - PointerHalfSize,
            (int) pointer.X + PointerHalfSize, (int) pointer.Y + PointerHalfSize
        );
    }
}
