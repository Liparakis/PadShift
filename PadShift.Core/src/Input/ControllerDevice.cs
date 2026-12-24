namespace PadShift.Core.Input;

/// <summary>One connected controller, as the platform sees it.</summary>
/// <param name="Key">Recognizes this controller again. Lowercase hex digits that reveal no serial number.</param>
/// <param name="Name">What the controller calls itself.</param>
/// <param name="Kind">The built-in type it behaves like.</param>
/// <param name="Extras">The extra buttons it reports on their own.</param>
public sealed record ControllerDevice(string Key, string Name, ControllerType Kind, IReadOnlyList<PadControl> Extras);
