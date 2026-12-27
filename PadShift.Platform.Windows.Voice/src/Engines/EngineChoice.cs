namespace PadShift.Platform.Windows.Voice.Engines;

/// <summary>Which engine a language uses, from a comparison on the owner's voice. See <c>docs/VOICE.md</c>.</summary>
internal static class EngineChoice
{
    /// <exception cref="FileNotFoundException">The model was not downloaded.</exception>
    public static ISpeechEngine Open(string models, string language)
    {
        var isEnglish = language == "en";
        var folder = Path.Combine(models, isEnglish ? "parakeet" : "whisper");
        foreach (var file in isEnglish ? ParakeetEngine.Files : [WhisperEngine.File])
        {
            // The engines end the process when a file is missing.
            if (!File.Exists(Path.Combine(folder, file))) throw new FileNotFoundException("A speech model is missing.");
        }

        return isEnglish ? new ParakeetEngine(folder) : new WhisperEngine(folder, language);
    }
}
