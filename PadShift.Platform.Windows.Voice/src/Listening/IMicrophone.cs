namespace PadShift.Platform.Windows.Voice.Listening;

/// <summary>
///     A microphone that is on from the moment it exists until it is disposed. 16000 samples a second, one channel,
///     from -1 to 1.
/// </summary>
internal interface IMicrophone : IDisposable {
    /// <summary>
    ///     Puts the next tenth of a second into a buffer and returns how many samples that were, or 0 when there is none
    ///     yet. Never waits.
    /// </summary>
    /// <param name="target">Has room for <see cref="VoiceSession.PartSamples" />.</param>
    int Take(Span<float> target);

    /// <summary>Stops recording. What was heard so far can still be taken, down to the last moment.</summary>
    void Stop();
}
