namespace PadShift.Lab.Storage;

/// <summary>Where the user's profiles, pages, and scripts are.</summary>
/// <remarks>
///     They used to be in Documents. OneDrive copies that folder to other computers, scripts included, and the ransomware
///     protection of Windows lets no unknown program write there. The old folder is copied once and never changed, so an
///     older PadShift still finds it.
/// </remarks>
internal static class DataFolder {
    public static string Usual => Choose(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PadShift"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PadShift Lab")
    );

    /// <returns>The folder to use, which may still have to be made. The old one, if it cannot be copied.</returns>
    internal static string Choose(string folder, string old) {
        if (Directory.Exists(folder) || !Directory.Exists(old)) return folder;
        var unfinished = folder + ".part";
        try {
            if (Directory.Exists(unfinished)) Directory.Delete(unfinished, true);
            Copy(new DirectoryInfo(old), unfinished);
            // At once, so a copy that was interrupted is never taken for a whole one.
            Directory.Move(unfinished, folder);
            return folder;
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            return old;
        }
    }

    private static void Copy(DirectoryInfo from, string to) {
        Directory.CreateDirectory(to);
        foreach (var file in from.EnumerateFiles()) file.CopyTo(Path.Combine(to, file.Name));
        foreach (var folder in from.EnumerateDirectories()) Copy(folder, Path.Combine(to, folder.Name));
    }
}
