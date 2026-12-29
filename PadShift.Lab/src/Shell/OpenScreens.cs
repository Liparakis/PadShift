using PadShift.Lab.Dialogs;

namespace PadShift.Lab.Shell;

/// <summary>Opens and leaves the screens of the window. UI thread only.</summary>
internal sealed class OpenScreens(AppWindow app) {
    private readonly Trail _trail = new();

    /// <summary>The open screen, or null for the front page.</summary>
    public Screen? Shown { get; private set; }

    /// <summary>The main page that is open or below a menu, or null for the front page.</summary>
    public Screen? Page => Shown is null or { IsPage: true } ? Shown : _trail.Page;

    /// <summary>Whether the front page is seen, alone or below a drop-down.</summary>
    public bool IsFront => Shown is null || (Shown.IsDropDown && _trail.Last is null);

    /// <summary>What to focus on the front page after everything is left.</summary>
    public string FrontFocus { get; set; } = "";

    /// <summary>How the open screen was reached.</summary>
    public IReadOnlyList<Trail.Step> Way => _trail.Steps;

    /// <param name="way">How it was reached before, when it is opened again.</param>
    public void Open(Screen screen, IReadOnlyList<Trail.Step>? way) {
        if (Shown is not null || app.Desk.IsArranging) _trail.Go(Shown, app.CurrentFocus, screen);
        else {
            FrontFocus = app.CurrentFocus;
            _trail.Clear();
        }

        if (way is not null) _trail.Use(way);
        app.Desk.Pause();
        Replace(screen);
        app.Draw(screen.FirstFocus);
    }

    /// <summary>Goes to the front page to arrange it. Being done leads back here.</summary>
    public void Arrange(string? block) {
        _trail.Go(Shown, app.CurrentFocus, null);
        Replace(null);
        app.Desk.StartArranging(app.Desk.Home, block);
    }

    /// <summary>Goes back to the screen before.</summary>
    /// <param name="focus">What to focus when that is the front page.</param>
    public void Back(string? focus) {
        if (_trail.Back() is not { } step) {
            Close(focus, true);
            return;
        }

        if (step.Screen is { IsDropDown: true }) {
            // It opens below its button, so what has that button comes first.
            Replace(_trail.Last?.Screen);
            app.Draw(_trail.Last?.Focus ?? FrontFocus);
        }

        Replace(step.Screen);
        if (step.Screen is null) app.Desk.StartArranging(app.Desk.Home);
        app.Draw(step.Focus);
    }

    /// <summary>Leaves everything up to the last main page, or to the front page.</summary>
    public void Close(string? focus, bool toFront) {
        var step = toFront || Shown is null or { IsPage: true } ? null : _trail.BackToPage();
        if (step is null) _trail.Clear();
        Replace(step?.Screen);
        app.Draw(focus ?? step?.Focus ?? FrontFocus);
    }

    private void Replace(Screen? screen) {
        var closed = Shown;
        Shown = screen;
        closed?.Closed();
    }
}
