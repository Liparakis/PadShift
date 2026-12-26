using Microsoft.Win32;

namespace PadShift.Platform.Windows.Desktop;

/// <summary>Whether Windows blurs what is behind a window: Settings, Personalization, Colors, Transparency effects.</summary>
public static class SystemGlass
{
    public static bool IsBlurOn =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 1) is not 0;
}
