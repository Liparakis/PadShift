namespace PadShift.Platform.Windows.Voice.Listening;

/// <summary>A microphone that is on from the moment it exists until it is disposed. 16000 samples a second, one channel, from -1 to 1.</summary>
internal interface IMicrophone : IDisposable
{
    /// <summary>The next tenth of a second, or null when there is none yet. Never waits.</summary>
    float[]? Take();
}
