namespace PadShift.Platform.Windows.Voice.Engines;

/// <summary>
///     The graphics card cannot be used, or stopped working. The user chose it, so this is said and not worked
///     around.
/// </summary>
internal sealed class GraphicsCardException(Exception cause)
    : Exception("The graphics card could not run the model.", cause);
