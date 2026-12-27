using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PadShift.Lab.Overlay;

namespace PadShift.Lab.Shell;

/// <summary>Puts a theme on the app window's own surface, and its accent and glass on the overlay.</summary>
internal static class WindowLook {
    public static void Use(Window window, Panel body, Theme theme) {
        window.Background = body.Background = theme.Paper;
        var wallpaper = body.Children.OfType<WallpaperView>().Single();
        (wallpaper.IsVisible, wallpaper.Veil) = (theme.IsGlass, theme.Veil);
        var mist = body.Children.OfType<Mist>().Single();
        mist.IsVisible = theme is { IsGlass: false, Style.IsLit: false };
        if (mist.IsVisible) mist.Use(theme.Foreground);
        OverlayPalette.Use(AccentColor.Of(theme.AccentHue, true), theme.IsGlass);
    }

    /// <summary>Two strips along the top that nobody sees, to move and to resize the window with.</summary>
    public static Control[] Handles(double titleBarHeight) => [
        Handle(titleBarHeight, WindowDecorationsElementRole.TitleBar), Handle(5, WindowDecorationsElementRole.ResizeN)
    ];

    private static Border Handle(double height, WindowDecorationsElementRole role) {
        var handle = new Border
            { Height = height, VerticalAlignment = VerticalAlignment.Top, Background = Brushes.Transparent };
        WindowDecorationProperties.SetElementRole(handle, role);
        return handle;
    }

    /// <summary>What lies behind an open screen is blurred, so the screen can be glass.</summary>
    public static void Frost(Control behind, bool isOn) {
        if (isOn != behind.Effect is not null) behind.Effect = isOn ? new BlurEffect { Radius = 24 } : null;
    }
}
