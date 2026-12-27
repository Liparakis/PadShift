namespace PadShift.Platform.Windows.Voice.Engines;

/// <summary>Turns speech into text on this PC. One call at a time.</summary>
internal interface ISpeechEngine : IDisposable
{
    string Transcribe(float[] sound, string? hints);
}
