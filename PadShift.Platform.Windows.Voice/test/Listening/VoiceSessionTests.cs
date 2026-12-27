using PadShift.Platform.Windows.Voice.Engines;
using PadShift.Platform.Windows.Voice.Listening;
using PadShift.Voice.Messages;

namespace PadShift.Platform.Windows.Voice.Tests.Listening;

/// <summary>With a made-up microphone and engine. Nothing is recorded.</summary>
public sealed class VoiceSessionTests : IDisposable
{
    private readonly List<VoiceEvent> _events = [];
    private readonly List<string> _opened = [];
    private readonly FakeEngine _engine = new();
    private readonly VoiceSession _session;
    private FakeMicrophone _microphone = new();
    private Exception? _problem;

    public VoiceSessionTests() => _session = new VoiceSession(() => _microphone = new FakeMicrophone { IsMissing = _problem is InvalidOperationException }.Open(), Open, _events.Add);

    public void Dispose() => _session.Dispose();

    [Fact]
    public void WhatWasSaidWhileTheButtonWasHeldComesBackAsText()
    {
        Listen();
        Hear(talking: 20, silent: 40);
        Assert.True(_session.IsListening); // A pause does not end it while the button is held.
        Finish();
        Assert.Equal([VoiceEventKind.Listening, VoiceEventKind.Thinking, VoiceEventKind.Final], _events.Select(e => e.Kind));
        Assert.Equal("hello", _events[^1].Text);
        Assert.Equal(60 * VoiceSession.PartSamples, _engine.Heard);
        Assert.False(_microphone.IsOn);
    }

    [Fact]
    public void WithoutAButtonSilenceEndsIt()
    {
        Listen(stopsBySilence: true);
        Hear(talking: 10, silent: VoiceSession.SilentParts);
        Assert.Equal(VoiceEventKind.Final, _events[^1].Kind);
        Assert.False(_microphone.IsOn);
    }

    [Fact]
    public void SilenceNeverReachesTheEngine()
    {
        Listen(stopsBySilence: true);
        Hear(talking: 1, silent: VoiceSession.UnheardParts);
        Assert.Equal(VoiceProblem.NothingHeard, _events[^1].Problem);
        Assert.Equal(0, _engine.Heard);
    }

    [Fact]
    public void TheMicrophoneTurnsOffByItselfWhenNobodyEndsIt()
    {
        Listen();
        Hear(talking: VoiceSession.LongestParts + 50, silent: 0);
        Assert.False(_microphone.IsOn);
        Assert.Equal(VoiceSession.LongestParts * VoiceSession.PartSamples, _engine.Heard);
    }

    [Fact]
    public void CancelForgetsEverything()
    {
        Listen();
        Hear(talking: 20, silent: 0);
        _session.Handle(new VoiceRequest(1, VoiceRequestKind.Cancel));
        Finish();
        Assert.False(_microphone.IsOn);
        Assert.Equal([VoiceEventKind.Listening], _events.Select(e => e.Kind));
        Assert.All(_microphone.Given, part => Assert.All(part, sample => Assert.Equal(0, sample)));
    }

    [Fact]
    public void AnEndThatBelongsToTheTimeBeforeIsIgnored()
    {
        Listen(2);
        _session.Handle(new VoiceRequest(1, VoiceRequestKind.Finish));
        Assert.True(_session.IsListening);
    }

    [Fact]
    public void TheEngineIsKeptUntilTheLanguageChanges()
    {
        foreach (var language in (string[])["en", "en", "el"])
        {
            Listen(language: language);
            Hear(talking: 5, silent: 0);
            Finish();
        }

        Assert.Equal(["en", "el"], _opened);
    }

    [Theory]
    [InlineData(typeof(InvalidOperationException), VoiceProblem.NoMicrophone)]
    [InlineData(typeof(FileNotFoundException), VoiceProblem.NoModel)]
    [InlineData(typeof(DllNotFoundException), VoiceProblem.EngineFailed)]
    public void SaysWhatWentWrongAndWorksAgainAfterwards(Type problem, VoiceProblem expected)
    {
        _problem = (Exception)Activator.CreateInstance(problem)!;
        Listen();
        Hear(talking: 5, silent: 0);
        Finish();
        Assert.Equal(expected, _events[^1].Problem);
        Assert.False(_session.IsListening);

        _problem = null;
        Listen(2);
        Hear(talking: 5, silent: 0);
        Finish(2);
        Assert.Equal(new VoiceEvent(2, VoiceEventKind.Final, "hello"), _events[^1]);
    }

    private void Listen(int id = 1, bool stopsBySilence = false, string language = "en")
    {
        _session.Handle(new VoiceRequest(id, VoiceRequestKind.Listen, language));
        if (stopsBySilence) _session.Handle(new VoiceRequest(id, VoiceRequestKind.FinishAfterSilence));
    }

    private void Finish(int id = 1) => _session.Handle(new VoiceRequest(id, VoiceRequestKind.Finish));

    private void Hear(int talking, int silent)
    {
        for (var i = 0; i < talking + silent; i++) _microphone.Waiting.Enqueue(Enumerable.Repeat(i < talking ? 0.1f : 0.001f, VoiceSession.PartSamples).ToArray());
        _session.Update();
    }

    private ISpeechEngine Open(string language)
    {
        if (_problem is not null) throw _problem;
        lock (_opened) _opened.Add(language);
        return _engine;
    }

    private sealed class FakeMicrophone : IMicrophone
    {
        public Queue<float[]> Waiting { get; } = [];
        public List<float[]> Given { get; } = [];
        public bool IsMissing { get; init; }
        public bool IsOn { get; private set; }

        public FakeMicrophone Open()
        {
            if (IsMissing) throw new InvalidOperationException();
            IsOn = true;
            return this;
        }

        public float[]? Take()
        {
            Assert.True(IsOn);
            if (!Waiting.TryDequeue(out var part)) return null;
            Given.Add(part);
            return part;
        }

        public void Dispose() => IsOn = false;
    }

    private sealed class FakeEngine : ISpeechEngine
    {
        public int Heard { get; private set; }

        public string Transcribe(float[] sound, string? hints)
        {
            Heard = sound.Length;
            return "hello";
        }

        public void Dispose()
        {
        }
    }
}
