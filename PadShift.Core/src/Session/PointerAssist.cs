using System.Numerics;
using PadShift.Core.Discovery;
using PadShift.Core.Motion;
using PadShift.Core.Navigation;
using PadShift.Core.Scene;
using PadShift.Core.Settings;

namespace PadShift.Core.Session;

/// <summary>Knows which item the pointer is on, and helps it there with the magnet and by slowing down. Input thread only.</summary>
internal sealed class PointerAssist(IDiscovery discovery, HabitTracker habits) {
    private readonly HoverFinder _hover = new();
    private readonly Magnet _magnet = new();

    /// <summary>What the pointer is on or near, which can be a title bar.</summary>
    public Target? Nearby { get; private set; }

    /// <summary>The same without title bars, which are no items.</summary>
    public Target? Item => TitleBar.Is(Nearby) ? null : Nearby;

    public void Forget() {
        Nearby = null;
    }

    /// <param name="abilities">What helps with items of apps.</param>
    /// <param name="practice">Takes the place of the items during a calibration.</param>
    /// <param name="idle">Seconds since items were last wanted.</param>
    /// <param name="mayLearn">False in PadShift's own window.</param>
    public Vector2 Adjust(
        Vector2 velocity,
        Vector2 stick,
        Vector2 pointer,
        Abilities abilities,
        PracticeTarget? practice,
        double idle,
        bool mayLearn,
        double now,
        double seconds,
        LabSettings settings
    ) {
        var active = practice?.Abilities ?? abilities;
        var isHelped = (active & (Abilities.Magnet | Abilities.Slowdown)) != 0;

        // Once reading has stopped, what was read is too old to say what the pointer has moved onto.
        if (abilities == Abilities.None) Nearby = null;
        else if (idle < settings.DiscoveryIdleSeconds) {
            Nearby = _hover.Find(
                discovery.Current, pointer, isHelped ? settings.MagnetRadius : 0, settings.WindowHandleHeight
            );
        } else if (Nearby?.Visible.Contains(pointer) != true) Nearby = null;

        var strength = habits.Follow(discovery.Current, Item, pointer, stick != Vector2.Zero && mayLearn, seconds);
        if (!isHelped) return velocity;
        var near = practice is null ? Item : practice.Near(pointer, settings.MagnetRadius);
        return _magnet.Adjust(
            active, strength, velocity, stick, pointer, near, practice is null ? _hover.Ahead(stick) : null, now,
            seconds, settings
        );
    }
}
