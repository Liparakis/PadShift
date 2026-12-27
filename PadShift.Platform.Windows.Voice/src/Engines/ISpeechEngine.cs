namespace PadShift.Platform.Windows.Voice.Engines;

/// <summary>Turns speech into text on this PC. One call at a time.</summary>
internal interface ISpeechEngine : IDisposable {
    /// <param name="sound">16000 samples a second. Not kept.</param>
    string Transcribe(ReadOnlySpan<float> sound);
}
