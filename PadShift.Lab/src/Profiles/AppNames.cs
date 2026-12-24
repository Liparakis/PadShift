using System.Globalization;

namespace PadShift.Lab.Profiles;

/// <summary>What to call an app that is only known by its program file.</summary>
internal static class AppNames
{
    public static string Of(string app) => app == "explorer" ? "Desktop and folders" : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(app);
}
