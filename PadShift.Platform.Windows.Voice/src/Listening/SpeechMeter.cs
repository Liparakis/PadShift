namespace PadShift.Platform.Windows.Voice.Listening;

/// <summary>
///     Tells talking from silence by how loud it is. Speech engines make up words from silence, so they only get what
///     this has heard.
/// </summary>
internal sealed class SpeechMeter {
    // shortcut: fixed levels, measured with one headset. Adapt them to the noise of the room when someone is not heard.
    private const float Starts = 0.015f, GoesOn = 0.008f;
    private const int PartsToStart = 2;
    private int _loud;

    public bool HasHeard { get; private set; }

    /// <summary>Tenths of a second since the last word.</summary>
    public int QuietParts { get; private set; }

    public void Add(ReadOnlySpan<float> part) {
        var sum = 0f;
        foreach (var sample in part) sum += sample * sample;
        var isLoud = MathF.Sqrt(sum / Math.Max(1, part.Length)) > (HasHeard ? GoesOn : Starts);
        _loud = isLoud ? _loud + 1 : 0;
        HasHeard |= _loud >= PartsToStart;
        QuietParts = isLoud ? 0 : QuietParts + 1;
    }
}
