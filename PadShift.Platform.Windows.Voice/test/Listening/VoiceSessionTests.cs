using PadShift.Platform.Windows.Voice.Engines;
using PadShift.Platform.Windows.Voice.Listening;
using PadShift.Voice.Messages;

namespace PadShift.Platform.Windows.Voice.Tests.Listening;

/// <summary>With a made-up microphone and engine. Nothing is recorded.</summary>
public sealed class VoiceSessionTests : IDisposable
{
    private readonly List<VoiceEvent> _events = [];
    private int _opened;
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
        Assert.True(_engine.Heard >= 20 * VoiceSession.PartSamples);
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
    }

    [Fact]
    public void AnEndThatBelongsToTheTimeBeforeIsIgnored()
    {
        Listen(2);
        _session.Handle(new VoiceRequest(1, VoiceRequestKind.Finish));
        Assert.True(_session.IsListening);
    }

    [Fact]
    public void TheEngineIsOpenedOnceAndNothingIsHeardTwice()
    {
        for (var i = 0; i < 3; i++)
        {
            Listen();
            Hear(talking: 5, silent: 0);
            Finish();
            Assert.Equal(5 * VoiceSession.PartSamples, _engine.Heard);
        }

        Assert.Equal(1, _opened);
    }

    [Fact]
    public void TheEndOfTheLastWordIsHeardToo()
    {
        Listen();
        Hear(talking: 5, silent: 0);
        _microphone.Rest = Enumerable.Repeat(0.1f, 700).ToArray();
        Finish();
        Assert.Equal(5 * VoiceSession.PartSamples + 700, _engine.Heard);
    }

    [Fact]
    public void AfterAPauseTheTextIsReadyBeforeTheEnd()
    {
        Listen();
        HearUntilWorkedAhead(talking: 20, times: 1);
        Finish();
        Assert.Equal("hello", _events[^1].Text);
        Assert.Equal(1, _engine.Times);
    }

    [Fact]
    public void AFinishedSentenceIsNotWorkedOutAgain()
    {
        _engine.Answer = time => time == 1 ? "One." : "Two";
        Listen();
        HearUntilWorkedAhead(talking: 60, times: 1);
        Hear(talking: 30, silent: 0);
        Finish();
        Assert.Equal("One. Two", _events[^1].Text);
        Assert.True(_engine.Heard < 60 * VoiceSession.PartSamples);
    }

    [Theory]
    [InlineData(60, "I would")]
    [InlineData(20, "Yes.")]
    public void AnUnfinishedOrShortOneIsWorkedOutAgainAsAWhole(int talking, string first)
    {
        _engine.Answer = time => time == 1 ? first : "All of it.";
        Listen();
        HearUntilWorkedAhead(talking, times: 1);
        Hear(talking: 30, silent: 0);
        Finish();
        Assert.Equal("All of it.", _events[^1].Text);
        Assert.True(_engine.Heard >= (talking + 30) * VoiceSession.PartSamples);
    }

    [Fact]
    public void WhatWasWorkedOutBeforeACancelIsForgotten()
    {
        _engine.Answer = time => time == 1 ? "Secret." : "New";
        Listen();
        HearUntilWorkedAhead(talking: 60, times: 1);
        _session.Handle(new VoiceRequest(1, VoiceRequestKind.Cancel));
        Listen(2);
        Hear(talking: 5, silent: 0);
        Finish(2);
        Assert.Equal("New", _events[^1].Text);
        Assert.Equal(5 * VoiceSession.PartSamples, _engine.Heard);
    }

    [Fact]
    public void AfterAFailureTheNextTimeStartsWithANewEngine()
    {
        _engine.Answer = _ => throw new GraphicsCardException(new InvalidOperationException());
        Listen();
        Hear(talking: 5, silent: 0);
        Finish();
        Assert.Equal(VoiceProblem.GraphicsCardFailed, _events[^1].Problem);
        _engine.Answer = _ => "hello";
        Listen(2);
        Hear(talking: 5, silent: 0);
        Finish(2);
        Assert.Equal("hello", _events[^1].Text);
        Assert.Equal(2, _opened);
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

    private void Listen(int id = 1, bool stopsBySilence = false)
    {
        _session.Handle(new VoiceRequest(id, VoiceRequestKind.Listen));
        if (stopsBySilence) _session.Handle(new VoiceRequest(id, VoiceRequestKind.FinishAfterSilence));
    }

    private void Finish(int id = 1) => _session.Handle(new VoiceRequest(id, VoiceRequestKind.Finish));

    private void Hear(int talking, int silent)
    {
        for (var i = 0; i < talking + silent; i++) _microphone.Waiting.Enqueue(Enumerable.Repeat(i < talking ? 0.1f : 0.001f, VoiceSession.PartSamples).ToArray());
        _session.Update();
    }

    // The engine opens on another thread, so how much silence that takes differs.
    private void HearUntilWorkedAhead(int talking, int times)
    {
        Hear(talking, 0);
        for (var i = 0; i < 400 && _engine.Times < times; i++)
        {
            Hear(0, 1);
            Thread.Sleep(5);
        }

        Assert.Equal(times, _engine.Times);
    }

    private ISpeechEngine Open()
    {
        if (_problem is not null) throw _problem;
        Interlocked.Increment(ref _opened);
        return _engine;
    }

    private sealed class FakeMicrophone : IMicrophone
    {
        public Queue<float[]> Waiting { get; } = [];
        public float[]? Rest { get; set; }
        public bool IsMissing { get; init; }
        public bool IsOn { get; private set; }

        public FakeMicrophone Open()
        {
            if (IsMissing) throw new InvalidOperationException();
            IsOn = true;
            return this;
        }

        public int Take(Span<float> target)
        {
            Assert.True(IsOn);
            if (!Waiting.TryDequeue(out var part)) return 0;
            part.CopyTo(target);
            return part.Length;
        }

        public void Stop()
        {
            if (Rest is not null) Waiting.Enqueue(Rest);
        }

        public void Dispose() => IsOn = false;
    }

    private sealed class FakeEngine : ISpeechEngine
    {
        public Func<int, string> Answer { get; set; } = _ => "hello";
        public int Heard { get; private set; }
        public int Times { get; private set; }

        public string Transcribe(ReadOnlySpan<float> sound)
        {
            Heard = sound.Length;
            return Answer(++Times);
        }

        public void Dispose()
        {
        }
    }
}
