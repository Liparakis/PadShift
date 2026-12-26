using Avalonia.Controls;
using Avalonia.Media;
using PadShift.Lab.Overlay;

namespace PadShift.Lab.Shell;

/// <summary>Puts a theme on the app window's own surface, and its accent and glass on the overlay.</summary>
internal static class WindowLook
{
    public static void Use(Window window, Panel body, Theme theme)
    {
        window.Background = body.Background = theme.Paper;
        var wallpaper = body.Children.OfType<WallpaperView>().Single();
        (wallpaper.IsVisible, wallpaper.Veil) = (theme.IsGlass, theme.Veil);
        OverlayPalette.Use(AccentColor.Of(theme.AccentHue, isDark: true), theme.IsGlass);
    }

    /// <summary>What lies behind an open screen is blurred, so the screen can be glass.</summary>
    public static void Frost(Control behind, bool isOn)
    {
        if (isOn != behind.Effect is not null) behind.Effect = isOn ? new BlurEffect { Radius = 24 } : null;
    }
}
