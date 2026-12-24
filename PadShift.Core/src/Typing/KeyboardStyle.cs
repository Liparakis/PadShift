namespace PadShift.Core.Typing;

/// <summary>How keys are chosen. The owner compares these, so the style is not saved yet.</summary>
public enum KeyboardStyle
{
    /// <summary>One selection moves from key to key.</summary>
    OneByOne,
    /// <summary>Each stick points at a key of its own half, and the trigger on that side types it.</summary>
    TwoSticks,
    /// <summary>The left stick picks four letters, and one of the four main buttons types one.</summary>
    Radial,
}
