namespace PadShift.Voice.Messages;

public enum VoiceRequestKind
{
    Listen,
    /// <summary>Goes on listening, but finishes by itself once the user stops talking. For when no button is held.</summary>
    FinishAfterSilence,
    Finish,
    Cancel,
}

/// <summary>What PadShift asks of the voice process.</summary>
/// <param name="Id">Counts the times the user speaks. Every answer carries it, so a late one is never taken for the next.</param>
/// <param name="Language">Two letters, such as "en". Only for <see cref="VoiceRequestKind.Listen"/>.</param>
/// <param name="Hints">Phrases the user is likely to say.</param>
public sealed record VoiceRequest(int Id, VoiceRequestKind Kind, string Language = "en", string? Hints = null);
