using System.Diagnostics;
using System.Numerics;
using PadShift.Core.Diagnostics;
using PadShift.Core.Discovery;
using PadShift.Core.Input;
using PadShift.Core.Navigation;
using PadShift.Core.Scene;
using PadShift.Core.Settings;

namespace PadShift.Core.Session;

/// <summary>What the D-pad asks for in one update. Nothing in it means nothing to do.</summary>
public readonly record struct DirectionStep {
    /// <summary>A direction to pass on as it is, since there is no jump.</summary>
    public Direction? Press { get; init; }

    /// <summary>The item to go to.</summary>
    public Target? Target { get; init; }

    /// <summary>How the last target was chosen, for the developer view.</summary>
    public Selection? Selection { get; init; }

    public string? Message { get; init; }
    public bool IsAtEdge { get; init; }

    /// <summary>A jump looked for items, so they are wanted.</summary>
    public bool HasLooked { get; init; }
}

/// <summary>Turns the D-pad into jumps from item to item, or into plain directions. Input thread only.</summary>
public sealed class DirectionControls(IDiscovery discovery, LabTimings timings) {
    // How long a jump waits for a window that is being read for the first time.
    private const double FirstReadWait = 0.6;
    private readonly JumpNavigator _jumps = new();

    private readonly DirectionRepeater _repeater = new();
    private (Direction Direction, double Deadline)? _waiting;

    /// <summary>Ignores what is held until it is pressed again.</summary>
    public void Reset() {
        _repeater.Reset();
        StopWaiting();
    }

    /// <summary>Gives up on a jump that waits for an app to be read.</summary>
    public void StopWaiting() {
        _waiting = null;
    }

    /// <param name="from">The item the pointer is on, if any.</param>
    public DirectionStep Update(
        PadButtons held,
        bool mayJump,
        Vector2 pointer,
        Target? from,
        double now,
        LabSettings settings
    ) {
        var repeat = _repeater.Update(
            held, now, settings.RepeatDelayMs / 1000, settings.RepeatIntervalMs / 1000, settings.RepeatAcceleration,
            settings.RepeatFastestMs / 1000
        );
        if (repeat is { } press) {
            if (!mayJump) return new DirectionStep { Press = press.Direction };
            return _waiting is null || press.IsFirst
                ? Jump(press.Direction, press.IsFirst, pointer, from, now, settings)
                : default;
        }

        if (_waiting is not { } waiting) return default;
        if (now < waiting.Deadline) return Jump(waiting.Direction, false, pointer, from, now, settings);
        StopWaiting();
        return new DirectionStep { Message = Texts.Of("direction_controls.could_not_read_this_app") };
    }

    private DirectionStep Jump(
        Direction direction,
        bool isFirst,
        Vector2 pointer,
        Target? from,
        double now,
        LabSettings settings
    ) {
        // Does nothing else while reading is off, so a comparison with it off measures only discovery.
        if (settings.DiscoveryEnabled <= 0) {
            return new DirectionStep {
                HasLooked = true, Message = isFirst ? Texts.Of("direction_controls.reading_app_targets_is_off") : null
            };
        }

        var started = Stopwatch.GetTimestamp();
        var scene = discovery.Current;
        var jump = _jumps.Press(scene, pointer, from, direction, isFirst, settings);
        if (jump.Outcome == JumpOutcome.Waiting) {
            if (isFirst || _waiting is null) _waiting = (direction, now + FirstReadWait);
            return new DirectionStep { HasLooked = true };
        }

        StopWaiting();
        timings.AddDecision(started, now - scene.CapturedAt);
        var step = new DirectionStep { HasLooked = true, Selection = jump.Selection };
        return jump.Outcome switch {
            JumpOutcome.Moved => step with { Target = jump.Selection.Chosen },
            JumpOutcome.AtEdge when isFirst => step with { IsAtEdge = true, Message = jump.Selection.Reason },
            JumpOutcome.NoTargets => step with {
                Press = direction, Message = Texts.Of("direction_controls.sending_arrow_keys", jump.Selection.Reason)
            },
            _ => step
        };
    }
}
