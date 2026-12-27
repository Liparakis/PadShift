using PadShift.Platform.Windows.Voice.Engines;
using PadShift.Voice.Messages;

namespace PadShift.Platform.Windows.Voice.Listening;

/// <summary>Listens when asked, and answers with the text. Knows neither the microphone nor the engine it uses.</summary>
/// <remarks>
/// One thread only. The engine is opened on another one while the user talks, so that is not waited for. It is kept for the next
/// time, until another language is asked for or the process ends.
/// </remarks>
internal sealed class VoiceSession(Func<IMicrophone> microphone, Func<string, ISpeechEngine> engineOf, Action<VoiceEvent> send) : IDisposable
{
    public const int Rate = 16000, PartSamples = Rate / 10;

    /// <summary>In tenths of a second. The microphone never stays on longer, whatever PadShift does.</summary>
    internal const int LongestParts = 600;
    internal const int SilentParts = 14, UnheardParts = 60;

    private readonly List<float[]> _parts = [];
    private IMicrophone? _microphone;
    private VoiceRequest _request = new(0, VoiceRequestKind.Cancel);
    private SpeechMeter _meter = new();
    private bool _stopsBySilence;
    private (string Language, Task<ISpeechEngine> Opening)? _engine;

    public bool IsListening => _microphone is not null;

    public void Handle(VoiceRequest request)
    {
        if (request.Kind == VoiceRequestKind.Listen) Listen(request);
        else if (!IsListening || request.Id != _request.Id) return;
        else if (request.Kind == VoiceRequestKind.FinishAfterSilence) _stopsBySilence = true;
        else if (request.Kind == VoiceRequestKind.Finish) Finish();
        else Forget();
    }

    /// <summary>Takes what was recorded since the last time. Call it often while <see cref="IsListening"/>.</summary>
    public void Update()
    {
        while (_microphone?.Take() is { } part)
        {
            _parts.Add(part);
            _meter.Add(part);
            var isOver = _stopsBySilence && _meter.QuietParts >= (_meter.HasHeard ? SilentParts : UnheardParts);
            if (isOver || _parts.Count >= LongestParts) Finish();
        }
    }

    public void Dispose()
    {
        Forget();
        CloseEngine();
    }

    private void Listen(VoiceRequest request)
    {
        Forget();
        (_request, _meter, _stopsBySilence) = (request, new SpeechMeter(), false);
        try
        {
            _microphone = microphone();
        }
        catch (InvalidOperationException)
        {
            Fail(VoiceProblem.NoMicrophone);
            return;
        }

        send(new VoiceEvent(request.Id, VoiceEventKind.Listening));
        if (_engine?.Language == request.Language && !_engine.Value.Opening.IsFaulted) return;
        CloseEngine();
        _engine = (request.Language, Task.Run(() => engineOf(request.Language)));
    }

    private void Finish()
    {
        // The last word may still be in the microphone.
        for (var part = _microphone!.Take(); part is not null && _parts.Count < LongestParts; part = _microphone.Take())
        {
            _parts.Add(part);
            _meter.Add(part);
        }

        var hasHeard = _meter.HasHeard;
        var sound = hasHeard ? _parts.SelectMany(p => p).ToArray() : [];
        Forget();
        if (!hasHeard)
        {
            Fail(VoiceProblem.NothingHeard);
            return;
        }

        send(new VoiceEvent(_request.Id, VoiceEventKind.Thinking));
        try
        {
            var text = _engine!.Value.Opening.GetAwaiter().GetResult().Transcribe(sound, _request.Hints);
            if (text.Length == 0) Fail(VoiceProblem.NothingHeard);
            else send(new VoiceEvent(_request.Id, VoiceEventKind.Final, text));
        }
        catch (FileNotFoundException)
        {
            Fail(VoiceProblem.NoModel);
        }
        catch (Exception e) when (e is not IOException)
        {
            // An engine can fail in any way. PadShift only needs to know that it did.
            Fail(VoiceProblem.EngineFailed);
        }
        finally
        {
            Array.Clear(sound);
        }
    }

    // Turns the microphone off and clears what it heard.
    private void Forget()
    {
        _microphone?.Dispose();
        _microphone = null;
        foreach (var part in _parts) Array.Clear(part);
        _parts.Clear();
    }

    private void Fail(VoiceProblem problem) => send(new VoiceEvent(_request.Id, VoiceEventKind.Failed, Problem: problem));

    private void CloseEngine()
    {
        var opening = _engine?.Opening;
        _engine = null;
        // Not waited for, since a model takes seconds to open.
        opening?.ContinueWith(o => o.Result.Dispose(), TaskContinuationOptions.OnlyOnRanToCompletion);
    }
}
