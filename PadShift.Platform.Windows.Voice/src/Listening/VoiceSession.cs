using System.Text;
using PadShift.Platform.Windows.Voice.Engines;
using PadShift.Voice.Messages;

namespace PadShift.Platform.Windows.Voice.Listening;

/// <summary>Listens when asked, and answers with the text. Knows neither the microphone nor the engine it uses.</summary>
/// <remarks>
/// One thread only. The engine is opened on another one while the user talks, so that is not waited for. It is kept until the
/// process ends. All sound is in one buffer, made once and cleared after every use.
/// While the user talks, it already works out what was said before each pause. So at the end only the last bit is left to do.
/// </remarks>
internal sealed class VoiceSession(Func<IMicrophone> microphone, Func<ISpeechEngine> openEngine, Action<VoiceEvent> send) : IDisposable
{
    public const int Rate = 16000, PartSamples = Rate / 10;

    /// <summary>In tenths of a second. The microphone never stays on longer, whatever PadShift does.</summary>
    internal const int LongestParts = 600;
    internal const int SilentParts = 14, UnheardParts = 60, PauseParts = 4;
    // Shorter ones are worked out again with what follows, since the engine understands more with more of the context.
    private const int ShortestPhrase = 5 * Rate;

    private readonly float[] _sound = new float[LongestParts * PartSamples];
    private readonly StringBuilder _text = new();
    // Up to _from it is in _text. The last word so far ended before _spoken.
    private int _samples, _from, _spoken, _id;
    // What was said up to End, worked out on another thread. Only one at a time, since the engine cannot do more.
    private (Task<string> Text, int End)? _ahead;
    private IMicrophone? _microphone;
    private SpeechMeter _meter = new();
    private bool _stopsBySilence;
    private Task<ISpeechEngine>? _engine;

    public bool IsListening => _microphone is not null;

    public void Handle(VoiceRequest request)
    {
        if (request.Kind == VoiceRequestKind.Listen) Listen(request.Id);
        else if (!IsListening || request.Id != _id) return;
        else if (request.Kind == VoiceRequestKind.FinishAfterSilence) _stopsBySilence = true;
        else if (request.Kind == VoiceRequestKind.Finish) Finish();
        else Forget();
    }

    /// <summary>Takes what was recorded since the last time. Call it often while <see cref="IsListening"/>.</summary>
    public void Update()
    {
        while (IsListening && TakePart())
        {
            var isOver = _stopsBySilence && _meter.QuietParts >= (_meter.HasHeard ? SilentParts : UnheardParts);
            if (isOver || IsFull) Finish();
            else WorkAhead();
        }
    }

    public void Dispose()
    {
        Forget();
        CloseEngine();
    }

    // Not waited for, since a model takes a second to open.
    private void CloseEngine()
    {
        _engine?.ContinueWith(o => o.Result.Dispose(), TaskContinuationOptions.OnlyOnRanToCompletion);
        _engine = null;
    }

    private bool IsFull => _samples + PartSamples > _sound.Length;

    private void Listen(int id)
    {
        Forget();
        (_id, _meter, _stopsBySilence) = (id, new SpeechMeter(), false);
        try
        {
            _microphone = microphone();
        }
        catch (InvalidOperationException)
        {
            Fail(VoiceProblem.NoMicrophone);
            return;
        }

        send(new VoiceEvent(id, VoiceEventKind.Listening));
        if (_engine is null or { IsFaulted: true }) _engine = Task.Run(openEngine);
    }

    private bool TakePart()
    {
        if (IsFull) return false;
        var part = _sound.AsSpan(_samples, PartSamples);
        part = part[.._microphone!.Take(part)];
        if (part.IsEmpty) return false;
        _samples += part.Length;
        _meter.Add(part);
        if (_meter.QuietParts == 0) _spoken = _samples;
        return true;
    }

    private void WorkAhead()
    {
        if (_ahead is { } ahead)
        {
            if (!ahead.Text.IsCompleted || _spoken <= ahead.End) return;
            _ahead = null;
            if (ahead.Text.IsCompletedSuccessfully) Keep(ahead.Text.Result, ahead.End);
        }

        if (!_meter.HasHeard || _meter.QuietParts < PauseParts || _spoken <= _from || _engine is not { IsCompletedSuccessfully: true }) return;
        var (engine, from, end) = (_engine.Result, _from, _samples);
        _ahead = (Task.Run(() => engine.Transcribe(_sound.AsSpan(from, end - from))), end);
    }

    // The user went on after a pause. A finished sentence stays as it is, anything else is worked out again as a whole.
    private void Keep(string text, int end)
    {
        if (end - _from < ShortestPhrase || text is not [.., '.' or '!' or '?']) return;
        _text.Append(text).Append(' ');
        _from = end;
    }

    private string Transcribe()
    {
        var engine = _engine!.GetAwaiter().GetResult();
        if (_ahead is { } ahead)
        {
            var text = ahead.Text.GetAwaiter().GetResult();
            if (_spoken <= ahead.End) return _text.Append(text).ToString();
            Keep(text, ahead.End);
        }

        return _text.Append(engine.Transcribe(_sound.AsSpan(_from, _samples - _from))).ToString().Trim();
    }

    private void Finish()
    {
        // The end of the last word is still on its way.
        _microphone!.Stop();
        while (TakePart())
        {
        }

        CloseMicrophone();
        try
        {
            if (_meter.HasHeard) Answer();
            else Fail(VoiceProblem.NothingHeard);
        }
        finally
        {
            ClearSound();
        }
    }

    private void Answer()
    {
        send(new VoiceEvent(_id, VoiceEventKind.Thinking));
        try
        {
            var text = Transcribe();
            if (text.Length == 0) Fail(VoiceProblem.NothingHeard);
            else send(new VoiceEvent(_id, VoiceEventKind.Final, text));
        }
        catch (FileNotFoundException)
        {
            Fail(VoiceProblem.NoModel);
        }
        catch (Exception e) when (e is not IOException)
        {
            // An engine can fail in any way. PadShift only needs to know that it did. The next time starts with a new one.
            CloseEngine();
            Fail(e is GraphicsCardException ? VoiceProblem.GraphicsCardFailed : VoiceProblem.EngineFailed);
        }
    }

    // Turns the microphone off and clears what it heard.
    private void Forget()
    {
        CloseMicrophone();
        ClearSound();
    }

    private void CloseMicrophone()
    {
        _microphone?.Dispose();
        _microphone = null;
    }

    private void ClearSound()
    {
        // It still reads the sound.
        if (_ahead is { } ahead) Task.WaitAny(ahead.Text);
        _ahead = null;
        _sound.AsSpan(0, _samples).Clear();
        _text.Clear();
        (_samples, _from, _spoken) = (0, 0, 0);
    }

    private void Fail(VoiceProblem problem) => send(new VoiceEvent(_id, VoiceEventKind.Failed, Problem: problem));
}
