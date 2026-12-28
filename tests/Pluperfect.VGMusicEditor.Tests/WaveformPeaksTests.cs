using Pluperfect.VGMusicEditor.Audio;

namespace Pluperfect.VGMusicEditor.Tests;

[TestFixture]
public class WaveformPeaksTests
{
    [Test]
    public void EachColumn_HoldsTheLowestAndHighestSampleOfItsFrames_AcrossChannels()
    {
        // Four stereo frames.
        var audio = new PcmAudio([0.1f, -0.2f, 0.4f, 0.0f, -0.6f, 0.3f, 0.2f, 0.9f], channels: 2, sampleRate: 8000);

        var peaks = WaveformPeaks.Of(audio, firstFrame: 0, framesPerColumn: 2, columns: 3);

        Assert.That(peaks, Is.EqualTo(new[] { (-0.2f, 0.4f), (-0.6f, 0.9f), (0f, 0f) }));
    }

    [Test]
    public void AColumnNarrowerThanAFrame_StillShowsTheFrameUnderIt()
    {
        var audio = new PcmAudio([0.5f, -0.5f], channels: 1, sampleRate: 8000);

        var peaks = WaveformPeaks.Of(audio, firstFrame: 0, framesPerColumn: 0.5, columns: 4);

        Assert.That(peaks, Is.EqualTo(new[] { (0.5f, 0.5f), (0.5f, 0.5f), (-0.5f, -0.5f), (-0.5f, -0.5f) }));
    }
}
