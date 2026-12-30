namespace PadShift.Lab.App;

/// <summary>Writes down where PadShift crashed, so it can be found and fixed. Nothing is sent.</summary>
internal static class CrashRecord {
    public const string FileName = "crash.txt";

    /// <param name="folder">Where the file goes. Each crash replaces the one before.</param>
    public static void Keep(string folder) {
        AppDomain.CurrentDomain.UnhandledException += (_, crash) => {
            try {
                Directory.CreateDirectory(folder);
                File.WriteAllText(
                    Path.Combine(folder, FileName),
                    $"{DateTimeOffset.Now:u}{Environment.NewLine}{Describe(crash.ExceptionObject as Exception)}"
                );
            } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
                // It crashes anyway.
            }
        };
    }

    /// <summary>The last one, or null.</summary>
    public static string? Read(string folder) {
        try {
            return File.Exists(Path.Combine(folder, FileName))
                ? File.ReadAllText(Path.Combine(folder, FileName))
                : null;
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            return null;
        }
    }

    /// <summary>What went wrong and where in the code. Without the messages, since they can hold names of files or
    /// windows.</summary>
    internal static string Describe(Exception? error) {
        return error is null
            ? "Unknown"
            : $"{error.GetType()}{Environment.NewLine}{error.StackTrace}{Environment.NewLine}" +
              (error.InnerException is { } inner ? Describe(inner) : "");
    }
}
