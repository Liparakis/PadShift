using Avalonia.Controls;

namespace PadShift.Lab.Dialogs;

/// <summary>One place that can have an action: a way of pressing a button, or a slice of the quick menu.</summary>
/// <param name="Title">What is being set, such as "Hold Circle". Every step of choosing shows it.</param>
/// <param name="Mark">Draws the button or the slice.</param>
/// <param name="Current">The ID of its action, or null while it does the usual.</param>
/// <param name="Usual">What it does without an action.</param>
/// <param name="Note">What having an action changes about the button, if that is easy to miss.</param>
/// <param name="Put">Gives it an action, or none, and goes back to where the result shows.</param>
/// <param name="Back">Goes back without a change.</param>
internal sealed record ActionSlot(string Title, Func<Control> Mark, string? Current, string Usual, string? Note, Action<string?> Put, Action Back)
{
    /// <summary>What it does now.</summary>
    public required string Now { get; init; }

    /// <summary>For an extra button: the buttons it can do the same as.</summary>
    public IReadOnlyList<(string Id, string Name, string Does, bool IsChosen, Action Use)> Same { get; init; } = [];

    /// <summary>An action that makes no sense there.</summary>
    public string? Hidden { get; init; }
}
