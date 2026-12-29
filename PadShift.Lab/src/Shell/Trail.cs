namespace PadShift.Lab.Shell;

/// <summary>The screens that led to the open one, so that going back always leads to the one before.</summary>
internal sealed class Trail {
    private readonly List<Step> _steps = [];

    /// <summary>The last main page on the way, or null when the front page is below.</summary>
    public Screen? Page => _steps.LastOrDefault(s => s.Screen?.IsPage == true)?.Screen;

    public Step? Last => _steps.LastOrDefault();
    public IReadOnlyList<Step> Steps => [.. _steps];

    public void Clear() {
        _steps.Clear();
    }

    public void Use(IEnumerable<Step> steps) {
        _steps.Clear();
        _steps.AddRange(steps);
    }

    /// <summary>Goes from one screen to another. One that is already on the way is gone back to, so nobody walks in
    /// circles.</summary>
    /// <param name="from">Null for the front page while it is arranged.</param>
    /// <param name="to">Null for the same.</param>
    public void Go(Screen? from, string focus, Screen? to) {
        var known = _steps.FindIndex(s => Equals(s.Screen?.Identity, to?.Identity));
        if (known >= 0) _steps.RemoveRange(known, _steps.Count - known);
        // One that waited for a button is done, and one that only shows a change is the same screen.
        else if (from?.IsRecording != true && !Equals(from?.Identity, to?.Identity)) _steps.Add(new Step(from, focus));
    }

    public Step? Back() {
        if (Last is not { } step) return null;
        _steps.RemoveAt(_steps.Count - 1);
        return step;
    }

    /// <summary>Goes back to the last main page, or takes all steps away when there is none.</summary>
    public Step? BackToPage() {
        while (Back() is { } step)
            if (step.Screen?.IsPage == true) return step;
        return null;
    }

    /// <param name="Screen">Null for the front page while it is arranged.</param>
    /// <param name="Focus">The ID of the control that led on.</param>
    public sealed record Step(Screen? Screen, string Focus);
}
