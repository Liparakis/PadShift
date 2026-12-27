namespace PadShift.Platform.Windows.Voice.Listening;

/// <summary>Which microphone the user chose in PadShift, which writes it down beside the model.</summary>
internal static class MicrophoneChoice {
    /// <returns>What Windows calls it, or null for the one Windows uses.</returns>
    /// <exception cref="InvalidOperationException">There is a choice that cannot be read. Another microphone is never used instead.</exception>
    public static string? Read(string folder) {
        try {
            return File.ReadLines(Path.Combine(folder, "microphone.txt")).FirstOrDefault();
        } catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException) {
            return null;
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            throw new InvalidOperationException("The chosen microphone cannot be read.", e);
        }
    }
}
