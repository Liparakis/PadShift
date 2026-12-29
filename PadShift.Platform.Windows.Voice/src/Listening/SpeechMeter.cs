namespace PadShift.Platform.Windows.Voice.Listening;

/// <summary>
///     Tells talking from silence by how loud it is. Speech engines make up words from silence, so they only get what
///     this has heard.
/// </summary>
/// <remarks>
///     Microphones differ a lot in how loud they are, and the engine understands quiet speech just as well. So it
///     compares with the quietest moment so far, and only the limits are fixed.
/// </remarks>
internal sealed class SpeechMeter {
    private const float LeastStart = 0.003f, MostStart = 0.015f, LeastGoesOn = 0.002f, MostGoesOn = 0.008f;
    private float _before, _loudest, _quietest = float.MaxValue;

    public bool HasHeard { get; private set; }

    /// <summary>Tenths of a second since the last word.</summary>
    public int QuietParts { get; private set; }

    public void Add(ReadOnlySpan<float> part) {
        var sum = 0f;
        foreach (var sample in part) sum += sample * sample;
        var level = MathF.Sqrt(sum / Math.Max(1, part.Length));
        _quietest = Math.Min(_quietest, level);
        // Two parts in a row, since a click is as loud as a word. Kept, because who talks at once is only told from
        // the room by the first gap between words.
        _loudest = Math.Max(_loudest, Math.Min(_before, level));
        _before = level;
        var starts = Math.Clamp(3 * _quietest, LeastStart, MostStart);
        HasHeard |= _loudest > starts;
        var goesOn = Math.Clamp(Math.Max(2 * _quietest, _loudest / 20), LeastGoesOn, MostGoesOn);
        QuietParts = level > (HasHeard ? goesOn : starts) ? 0 : QuietParts + 1;
    }
}
