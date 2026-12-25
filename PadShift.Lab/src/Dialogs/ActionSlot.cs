using Avalonia.Controls;

namespace PadShift.Lab.Dialogs;

/// <summary>One place that can have an action: a way of pressing a button, or a slice of the quick menu.</summary>
/// <param name="Title">What is being set, such as "Hold Circle". Every step of choosing shows it.</param>
/// <param name="Mark">Draws the button or the slice.</param>
/// <param name="Current">The ID of its action, or null while it does the usual.</param>
/// <param name="Put">Gives it an action, or none, and goes back to where the result shows.</param>
/// <param name="Back">Goes back without a change.</param>
internal sealed record ActionSlot(string Title, Func<Control> Mark, string? Current, Action<string?> Put, Action Back)
{
    /// <summary>What it does now.</summary>
    public required string Now { get; init; }

    /// <summary>The action that is the same as its usual job, if there is one. Choosing it only takes the user's action away.</summary>
    public string? UsualAction { get; init; }

    /// <summary>What taking its action away is called, or null when there is nothing to take away.</summary>
    public string? Reset { get; init; }

    /// <summary>What having an action changes about the button, if that is easy to miss.</summary>
    public string? Note { get; init; }

    /// <summary>An action that makes no sense there.</summary>
    public string? Hidden { get; init; }

    /// <summary>Whether it is a step of a sequence, which cannot hold another sequence.</summary>
    public bool IsStep { get; init; }
}
