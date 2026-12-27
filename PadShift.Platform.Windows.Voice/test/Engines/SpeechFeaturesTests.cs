using PadShift.Platform.Windows.Voice.Engines;

namespace PadShift.Platform.Windows.Voice.Tests.Engines;

public class SpeechFeaturesTests {
    private readonly SpeechFeatures _features = new();

    [Fact]
    public void ATonePutsItsOwnBandAheadWhileItSounds() {
        // Half silence, half a tone of 1000 Hz, which is a third of the way up on this scale of pitch.
        var sound = Enumerable.Range(0, 16000)
                              .Select(i => i < 8000 ? 0f : 0.3f * MathF.Sin(2 * MathF.PI * 1000 * i / 16000)).ToArray();
        var features = Compute(sound);
        var loudest = Enumerable.Range(0, SpeechFeatures.Bands)
                                .MaxBy(band => features[band * 100 + 75] - features[band * 100 + 25]);
        Assert.InRange(features[loudest * 100 + 75], 0.5f, 1.5f);
        Assert.InRange(features[loudest * 100 + 25], -1.5f, -0.5f);
    }

    [Fact]
    public void EveryBandIsEvenedOut() {
        var random = new Random(1);
        var features = Compute([.. Enumerable.Range(0, 16000).Select(_ => (float) random.NextDouble() - 0.5f)]);
        for (var band = 0; band < SpeechFeatures.Bands; band++) {
            var values = features.AsSpan(band * 100, 100).ToArray();
            Assert.Equal(0, values.Average(), 0.001);
            Assert.Equal(1, values.Sum(v => v * v) / 99, 0.001);
        }
    }

    [Fact]
    public void WhatWasHeardBeforeChangesNothingAndNothingIsCreated() {
        var sound = Enumerable.Range(0, 4000).Select(i => MathF.Sin(i * 0.1f)).ToArray();
        var first = Compute(sound);
        var again = new float[first.Length];
        _features.Compute(sound, again, 25);
        var before = GC.GetAllocatedBytesForCurrentThread();
        _features.Compute(sound, again, 25);
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        Assert.Equal(first, again);
    }

    [Fact]
    public void SilenceAndAlmostNothingAreNoProblem() {
        Assert.All(Compute(new float[3200]), v => Assert.Equal(0, v, 0.001));
        Assert.All(Compute([.. Enumerable.Repeat(0.1f, 160)]), v => Assert.True(float.IsFinite(v)));
        Assert.Empty(Compute(new float[100]));
    }

    private float[] Compute(float[] sound) {
        var features = new float[SpeechFeatures.FramesOf(sound.Length) * SpeechFeatures.Bands];
        _features.Compute(sound, features, SpeechFeatures.FramesOf(sound.Length));
        return features;
    }
}
