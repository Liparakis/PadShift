using System.Globalization;

namespace PadShift.Lab.Profiles;

/// <summary>What to call an app that is only known by its program file, or a kind of apps.</summary>
internal static class AppNames {
    public static string Of(string app) {
        return AppCategories.Find(app) is { } kind ? kind.Name :
            app == "explorer" ? Texts.Of("app_names.desktop_and_folders") :
            CultureInfo.InvariantCulture.TextInfo.ToTitleCase(app);
    }
}
