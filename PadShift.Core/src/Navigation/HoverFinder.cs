using System.Numerics;
using PadShift.Core.Scene;

namespace PadShift.Core.Navigation;

/// <summary>Finds the target under or near the pointer, whatever moved the pointer there.</summary>
/// <remarks>
///     Keeps the last answer, since this is asked on every reading. Scenes are immutable, so the answer
///     holds until the scene, the pointer or the radius changes. Also keeps which way the pointer is going.
/// </remarks>
public sealed class HoverFinder {
    // Pointer positions are whole pixels, so a shorter step says little about the direction.
    private const float HeadingStep = 6;

    // On a title bar only a button right beside the pointer attracts it. Otherwise the bar could not be held.
    private const double TitleBarRadius = 10;

    // Used again for every search, since a new list for each step of the pointer would be megabytes a second.
    private readonly List<Target> _targets = [];
    private Vector2? _anchor;

    private (SceneSnapshot Scene, Vector2 Pointer, double Radius, double BarHeight)? _asked;

    private Target? _found;
    private Vector2 _heading;
    private double _reach;

    /// <param name="radius">How far from the pointer a target may be. With 0 the pointer must be on it.</param>
    /// <param name="barHeight">The height of title bars, see <see cref="TitleBar" />. With 0 they are not found.</param>
    public Target? Find(SceneSnapshot scene, Vector2 pointer, double radius, double barHeight) {
        if (_asked is { } asked && ReferenceEquals(asked.Scene, scene) &&
            (asked.Pointer, asked.Radius, asked.BarHeight) == (pointer, radius, barHeight)) return _found;
        _asked = (scene, pointer, radius, barHeight);
        Follow(pointer);
        var before = _found;
        _found = null;
        _targets.Clear();
        if (scene.WindowAt(pointer) is not { } window) return null;
        var isRead = JumpNavigator.GroupTargets(scene, window.GroupId, pointer, _targets);
        var bar = isRead ? TitleBar.At(window, _targets, pointer, barHeight, before) : null;
        _reach = bar is null ? radius : Math.Min(radius, TitleBarRadius);
        return _found = TargetSelector.Nearest(_targets, pointer, _reach, _heading) ?? bar;
    }

    /// <summary>The target a stick points to from the one <see cref="Find" /> found last, within the same radius.</summary>
    public Target? Ahead(Vector2 stick) {
        return _found is null || stick == Vector2.Zero
            ? null
            : TargetSelector.Ahead(_targets, _asked!.Value.Pointer, Vector2.Normalize(stick), _reach, _found.Id);
    }

    private void Follow(Vector2 pointer) {
        var way = pointer - (_anchor ??= pointer);
        if (way.Length() < HeadingStep) return;
        (_heading, _anchor) = (Vector2.Normalize(way), pointer);
    }
}
