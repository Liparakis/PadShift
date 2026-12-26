using Avalonia.Controls;
using Avalonia.Media;
using PadShift.Lab.Overlay;
using PadShift.Platform.Windows.Desktop;

namespace PadShift.Lab.Shell;

/// <summary>Puts a theme on the app window's own surface, and its accent and glass on the overlay.</summary>
internal static class WindowLook
{
    public static void Use(Window window, Panel body, Theme theme)
    {
        // Without its transparency effects, Windows paints its blur as solid black. Plain see-through still works then.
        var isBlurred = theme.IsGlass && SystemGlass.IsBlurOn;
        WindowTransparencyLevel level = !theme.IsGlass ? WindowTransparencyLevel.None : isBlurred ? WindowTransparencyLevel.AcrylicBlur : WindowTransparencyLevel.Transparent;
        if (window.TransparencyLevelHint is not [var current] || current != level) window.TransparencyLevelHint = [level];
        window.Background = theme.IsGlass ? Brushes.Transparent : theme.Paper;
        body.Background = theme.Backdrop(isBlurred);
        OverlayPalette.Use(AccentColor.Of(theme.AccentHue, isDark: true), theme.IsGlass);
    }

    /// <summary>What lies behind an open screen is blurred, so the screen can be glass. PadShift does this itself.</summary>
    public static void Frost(Control behind, bool isOn)
    {
        if (isOn != behind.Effect is not null) behind.Effect = isOn ? new BlurEffect { Radius = 24 } : null;
    }
}
