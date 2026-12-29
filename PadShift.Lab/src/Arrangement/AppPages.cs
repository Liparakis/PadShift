using Avalonia.Controls;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Arrangement;

/// <summary>Shows the front page that belongs to the app the user came from, and the usual one for every other
/// app.</summary>
/// <remarks>
///     UI thread only. A hidden window changes nothing until it is shown, and nobody loses a menu they are in.
///     Windows itself does not count as an app unless it has a page, since going to the taskbar passes through it.
/// </remarks>
internal sealed class AppPages {
    private const string Windows = "explorer";
    private readonly AppWindow _window;

    // The app that came to the front since the page was last chosen, or null.
    private string? _next;

    public AppPages(AppWindow window) {
        _window = window;
        window.Opened += (_, _) => Show();
        window.Activated += (_, _) => Show();
    }

    /// <summary>Another app is in front. Null means PadShift itself.</summary>
    public void Follow(string? app) {
        if (app is null || (app == Windows && !_window.Desk.Shelf.Apps.ContainsKey(app))) return;
        _next = app;
        Show();
    }

    private void Show() {
        var desk = _window.Desk;
        if (_next is not { } app || !_window.IsVisible || _window.WindowState == WindowState.Minimized ||
            desk.IsArranging || !desk.Sheet.IsEnabled) return;
        _next = null;
        var page = desk.Shelf.PageFor(app);
        if (page.Id == desk.Layout.Id) return;
        var usual = desk.Shelf.Usual;
        Use(_window, page);
        // It is only shown for now. The user did not choose it for everything.
        desk.Shelf.Usual = usual;
        desk.Save();
    }

    /// <summary>Puts a page on the front, with its own look if it has one.</summary>
    public static void Use(AppWindow window, Layout page) {
        window.UseTheme(Theme.Of(window.Skins.For(window.Desk.Shelf.SkinOf(page), window.Skin.Definition)));
        window.UseLayout(page);
    }
}
