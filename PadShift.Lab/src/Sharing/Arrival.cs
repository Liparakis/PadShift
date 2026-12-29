namespace PadShift.Lab.Sharing;

/// <summary>Which shared page one of the user's own came from, so that a later edition can take its place.</summary>
/// <param name="Id">What the file calls the page.</param>
/// <param name="Edition">The edition that was added.</param>
/// <param name="Parts">The IDs of the buttons and blocks that came with it.</param>
internal sealed record Arrival(string Id, int Edition, IReadOnlyList<string>? Parts);
