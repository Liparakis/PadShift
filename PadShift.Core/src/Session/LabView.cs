using PadShift.Core.Geometry;
using PadShift.Core.Input;
using PadShift.Core.Navigation;
using PadShift.Core.Scene;
using PadShift.Core.Settings;
using PadShift.Core.Typing;
using PadShift.Core.Windowing;

namespace PadShift.Core.Session;

public enum SessionState {
    Running,

    /// <summary>Stopped by the user.</summary>
    Stopped,

    /// <summary>Silent because a full-screen app has focus.</summary>
    Silent,
    NoController
}

public enum HighlightState {
    Current,
    Suspect,
    Checking
}

public enum NoticeKind {
    Info,
    Warning
}

/// <param name="Id">Increases with each notice, so a repeated message still shows again.</param>
public sealed record Notice(long Id, string Text, NoticeKind Kind);

/// <summary>What the overlay shows. Published by the input thread whenever something visible changes.</summary>
public sealed record LabView {
    public static LabView Initial { get; } = new();

    public SessionState State { get; init; } = SessionState.NoController;
    public Abilities Abilities { get; init; }

    /// <summary>The layer whose modifier is held, so its controls can be shown.</summary>
    public InputLayer Layer { get; init; }

    /// <summary>The on-screen keyboard, while it is open.</summary>
    public KeyboardView? Keyboard { get; init; }

    /// <summary>The quick menu, while it shows.</summary>
    public QuickMenuView? Menu { get; init; }

    public Target? Highlight { get; init; }
    public HighlightState HighlightState { get; init; }
    public Selection? LastSelection { get; init; }
    public PixelRect? WindowOutline { get; init; }
    public WindowEdges WindowEdges { get; init; }
    public double CloseProgress { get; init; }
    public Notice? Notice { get; init; }

    /// <summary>Session clock when this view was decided. Used to time the overlay.</summary>
    public double DecidedAt { get; init; }
}

/// <summary>Counts for comparing abilities. No content or target names.</summary>
public sealed record UsageCounts(long TriggerClicks, long ButtonClicks, long Jumps, long RefusedClicks) {
    internal UsageCounts Clicked(bool byTrigger) {
        return byTrigger
            ? this with { TriggerClicks = TriggerClicks + 1 }
            : this with { ButtonClicks = ButtonClicks + 1 };
    }
}
