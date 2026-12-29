using System.Text.Json;
using PadShift.Core.Actions;
using PadShift.Lab.Storage;
using PadShift.Voice.Commands;

namespace PadShift.Lab.Speech;

/// <param name="Phrase">What is said, as the user wrote it.</param>
/// <param name="Action">The ID of the action it runs.</param>
internal sealed record OwnPhrase(string Phrase, string Action);

/// <summary>The voice commands the user made, in <c>phrases.json</c>.</summary>
/// <remarks>
///     Changed on the UI thread only. <see cref="All" /> is safe from any thread, since the list is replaced and never
///     changed. A file that cannot be read, or is from a newer version, is reported and never replaced.
/// </remarks>
internal sealed class OwnPhrases {
    public const int LongestPhrase = 40;
    private const int Version = 1;
    private const int Most = 200;
    private static readonly JsonSerializerOptions Readable = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly bool _canSave = true;
    private readonly string _path;
    private readonly List<string> _problems;
    private volatile IReadOnlyList<OwnPhrase> _all = [];

    public OwnPhrases(string root, List<string> problems) {
        (_path, _problems) = (Path.Combine(root, "phrases.json"), problems);
        if (!File.Exists(_path)) return;
        try {
            if (new FileInfo(_path).Length > LabFolder.LargestFile) throw new JsonException("The file is too large.");
            if (JsonSerializer.Deserialize<PhrasesFile>(File.ReadAllText(_path), Readable) is not
                { Version: Version, Phrases: { Count: <= Most } phrases }) throw new JsonException(
                "The version is unknown."
            );
            if (!phrases.All(IsValid) || phrases.DistinctBy(p => PhraseBook.Simplify(p.Phrase)).Count() <
                phrases.Count) throw new JsonException("A phrase is not valid.");
            _all = phrases;
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) {
            _canSave = false;
            problems.Add($"phrases.json was not used and is kept as it is: {e.Message}");
        }
    }

    public IReadOnlyList<OwnPhrase> All => _all;

    /// <summary>Why a phrase cannot be used, or null.</summary>
    /// <param name="old">The one it replaces, if any.</param>
    public string? ProblemOf(string phrase, OwnPhrase? old) {
        var said = PhraseBook.Simplify(phrase);
        return said.Length == 0 ? Texts.Of("voice_command.enter_what_you_say") :
            phrase.Length > LongestPhrase ? Texts.Of("user_actions.use_up_to_characters", LongestPhrase) :
            _all.Any(p => p != old && PhraseBook.Simplify(p.Phrase) == said) ? Texts.Of("voice_command.already_there") :
            null;
    }

    /// <summary>Adds one, or puts it in the place of an old one.</summary>
    /// <returns>False when it could not be saved, which is reported.</returns>
    public bool Put(OwnPhrase? old, OwnPhrase phrase) {
        if (old is not null) return Save([.. _all.Select(p => p == old ? phrase : p)]);
        if (_all.Count < Most) return Save([.. _all, phrase]);
        _problems.Add(Texts.Of("voice_command.there_is_room_for", Most));
        return false;
    }

    public void Remove(OwnPhrase phrase) {
        Save([.. _all.Where(p => p != phrase)]);
    }

    private static bool IsValid(OwnPhrase? phrase) {
        return phrase is { Phrase: { Length: <= LongestPhrase } said, Action: { } action } &&
               PhraseBook.Simplify(said).Length > 0 && BuiltInActions.IsActionId(action);
    }

    private bool Save(IReadOnlyList<OwnPhrase> phrases) {
        try {
            if (!_canSave) throw new IOException(Texts.Of("user_actions.the_file_there_could_not"));
            LabFolder.WriteSafely(_path, JsonSerializer.Serialize(new PhrasesFile(Version, [.. phrases]), Readable));
            _all = phrases;
            return true;
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            _problems.Add(Texts.Of("voice_command.not_saved", e.Message));
            return false;
        }
    }

    private sealed record PhrasesFile(int Version, List<OwnPhrase>? Phrases);
}
