using PadShift.Platform.Windows.Voice.Listening;

namespace PadShift.Platform.Windows.Voice.Tests.Listening;

public sealed class SpeechMeterTests {
    private readonly SpeechMeter _meter = new();

    private void Hear(params float[] levels) {
        foreach (var level in levels) _meter.Add(Enumerable.Repeat(level, VoiceSession.PartSamples).ToArray());
    }

    [Theory]
    [InlineData(0.0005f, 0.006f)]
    [InlineData(0.002f, 0.01f)]
    [InlineData(0.004f, 0.1f)]
    public void QuietAndLoudVoicesAreHeard(float room, float voice) {
        Hear(room, room, voice, voice, room);

        Assert.True(_meter.HasHeard);
        Assert.Equal(1, _meter.QuietParts);
    }

    [Fact]
    public void AVoiceThatStartsAtOnceIsHeardAtItsFirstGap() {
        Hear(0.01f, 0.01f);
        Assert.False(_meter.HasHeard);

        Hear(0.001f);
        Assert.True(_meter.HasHeard);
    }

    [Theory]
    [InlineData(0.0f, 0.0f)]
    [InlineData(0.0005f, 0.002f)]
    [InlineData(0.005f, 0.009f)]
    public void TheRoomIsNoVoice(float low, float high) {
        Hear(low, high, high, low, high, high, high, low);

        Assert.False(_meter.HasHeard);
    }

    [Fact]
    public void AClickIsNoVoice() {
        Hear(0.001f, 0.2f, 0.001f, 0.001f);

        Assert.False(_meter.HasHeard);
        Assert.Equal(2, _meter.QuietParts);
    }
}
