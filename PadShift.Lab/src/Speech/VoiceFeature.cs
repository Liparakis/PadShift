using PadShift.Core.Session;
using PadShift.Lab.Actions;
using PadShift.Lab.Storage;
using PadShift.Platform.Windows.Native;
using PadShift.Platform.Windows.Speech;

namespace PadShift.Lab.Speech;

/// <summary>Joins PadShift and the voice process. Everything about voice in the app goes through here.</summary>
internal sealed class VoiceFeature : IDisposable
{
    /// <summary>What can be spoken, with the name of the language in itself.</summary>
    public static readonly (string Id, string Name)[] Languages = [("en", "English"), ("el", "Ελληνικά")];
    private const int IntervalMs = 15;

    private readonly VoiceProcess _process;
    private readonly LabFolder _folder;
    private readonly Timer _timer;
    private volatile string _language;
    private int _isUpdating;

    /// <param name="models">Owned from here on.</param>
    public VoiceFeature(LabSession session, IDesktop desktop, UserActions actions, LabFolder folder, List<string> problems, VoiceModels models)
    {
        _folder = folder;
        _language = folder.LoadVoice(problems) is { } saved && Languages.Any(l => l.Id == saved) ? saved : Languages[0].Id;
        Models = models;
        _process = new VoiceProcess(Models.Program, Models.Folder);
        Control = new VoiceControl(session, desktop, _process.Send, () => _language, WhyNot, () => actions.All, () => MonotonicClock.Now);
        _process.Received += Control.Receive;
        // It only runs from the press of the button until the answer.
        _timer = new Timer(_ => Update());
    }

    public VoiceControl Control { get; }
    public VoiceModels Models { get; }
    public bool IsInstalled => Models.Program is not null;
    public string Language => _language;

    /// <summary>Input thread only.</summary>
    public void Start(bool isDictation)
    {
        Control.Start(isDictation);
        _timer.Change(IntervalMs, IntervalMs);
    }

    /// <exception cref="IOException">It is used, but could not be saved.</exception>
    public void Use(string language)
    {
        _language = language;
        _folder.SaveVoice(language);
    }

    public void Dispose()
    {
        _timer.Dispose();
        _process.Dispose();
        Models.Dispose();
    }

    private string? WhyNot() =>
        !IsInstalled ? Texts.Of("voice.not_in_this_version") : Models.IsReady(_language) ? null : Texts.Of("voice.not_downloaded");

    private void Update()
    {
        if (Interlocked.Exchange(ref _isUpdating, 1) != 0) return;
        Control.Update();
        if (!Control.IsBusy) _timer.Change(Timeout.Infinite, Timeout.Infinite);
        Volatile.Write(ref _isUpdating, 0);
    }
}
