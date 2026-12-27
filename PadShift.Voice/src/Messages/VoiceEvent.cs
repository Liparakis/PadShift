namespace PadShift.Voice.Messages;

public enum VoiceEventKind {
    /// <summary>The microphone is really on.</summary>
    Listening,

    /// <summary>The microphone is off, and the text is being worked out.</summary>
    Thinking,
    Final,
    Failed
}

public enum VoiceProblem {
    None,
    NoMicrophone,
    NothingHeard,
    NoModel,
    EngineFailed,
    GraphicsCardFailed
}

/// <summary>What the voice process says. Sound never leaves it.</summary>
/// <param name="Id">The one of the <see cref="VoiceRequest" />.</param>
/// <param name="Text">What was said. It is private and must never be logged or saved.</param>
public sealed record VoiceEvent(
    int Id,
    VoiceEventKind Kind,
    string Text = "",
    VoiceProblem Problem = VoiceProblem.None
);
