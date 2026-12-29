using Pluperfect.VGMusicEditor.Audio;

namespace Pluperfect.VGMusicEditor.Tests;

[TestFixture]
public class PcmAudioTests
{
    [Test]
    public void TheKeptPcm_IsTheKeptFramesInOrder_ThroughTheLoopEnd_LessTheCuts()
    {
        // Frame f holds f / 16 on the left and -f / 16 on the right, which round to f * 2048 at 16 bits.
        var samples = new float[10 * 2];
        for (int f = 0; f < 10; f++) (samples[f * 2], samples[f * 2 + 1]) = (f / 16f, -f / 16f);
        var marks = new TrackMarks(1, 9, LoopStart: 2, LoopEnd: 7) { Cuts = [new Cut(3, 5)] };

        short[] pcm = new PcmAudio(samples, 2, 44100).KeptPcm16(marks);

        Assert.That(pcm, Is.EqualTo(new short[] { 2048, -2048, 4096, -4096, 10240, -10240, 12288, -12288 }));
    }
}
