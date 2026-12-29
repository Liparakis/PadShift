using PadShift.Core.Session;
using PadShift.Lab.Actions;
using PadShift.Platform.Windows.Native;
using PadShift.Platform.Windows.Speech;

namespace PadShift.Lab.Speech;

/// <summary>Joins PadShift and the voice process. Everything about voice in the app goes through here.</summary>
internal sealed class VoiceFeature : IDisposable {
    private const int IntervalMs = 15;

    private readonly VoiceProcess _process;
    private readonly Timer _timer;
    private volatile string? _card;
    private int _isUpdating;

    /// <param name="models">Owned from here on.</param>
    public VoiceFeature(
        LabSession session, IDesktop desktop, UserActions actions, OwnPhrases phrases, VoiceModels models
    ) {
        Phrases = phrases;
        Models = models;
        Microphones = new VoiceMicrophones(models.Folder);
        _process = new VoiceProcess(Models.Program, Models.Folder);
        Control = new VoiceControl(
            session, desktop, _process.Send, WhyNot, () => actions.All, () => phrases.All, () => MonotonicClock.Now
        );
        _process.Received += Control.Receive;
        // It only runs from the press of the button until the answer.
        _timer = new Timer(_ => Update());
        _card = Models.Card;
        Models.Changed += StartAgainOnTheOther;
        if (Models.NeedsOnlyProgram) Models.Download();
    }

    public VoiceControl Control { get; }
    public VoiceModels Models { get; }
    public OwnPhrases Phrases { get; }
    public VoiceMicrophones Microphones { get; }
    public bool IsInstalled => Models.Program is not null;

    public void Dispose() {
        _timer.Dispose();
        _process.Dispose();
        Models.Dispose();
    }

    /// <summary>Input thread only.</summary>
    public void Start(bool isDictation) {
        Control.Start(isDictation);
        _timer.Change(IntervalMs, IntervalMs);
    }

    /// <exception cref="IOException">The model is in use.</exception>
    public void Remove() {
        _process.Stop();
        Models.Remove();
    }

    /// <param name="card">A graphics card, or null for the processor.</param>
    /// <exception cref="IOException">The model is in use.</exception>
    public void RunOn(string? card) {
        if (card == Models.Card) return;
        _process.Stop();
        if (card is null) Models.UseProcessor();
        else Models.UseCard(card);
    }

    // The process decides once, when it opens the model.
    private void StartAgainOnTheOther() {
        if (_card == Models.Card) return;
        _card = Models.Card;
        _process.Stop();
    }

    private string? WhyNot() {
        return !IsInstalled ? Texts.Of("voice.not_in_this_version") :
            Models.IsReady ? null : Texts.Of("voice.not_downloaded");
    }

    private void Update() {
        if (Interlocked.Exchange(ref _isUpdating, 1) != 0) return;
        Control.Update();
        if (!Control.IsBusy) _timer.Change(Timeout.Infinite, Timeout.Infinite);
        Volatile.Write(ref _isUpdating, 0);
    }
}
