using NVorbis;
using Pluperfect.VGMusicEditor.Audio;

namespace Pluperfect.VGMusicEditor.Tests;

[TestFixture]
public class OggExportTests
{
    private static (long Frames, int Channels, int Rate, string? LoopStart, string? LoopLength) Export(PcmAudio audio, TrackMarks marks)
    {
        using var folder = TestAudio.Folder();
        string path = folder.File("track.ogg");
        OggExport.Write(audio, marks, path);

        using var reader = new VorbisReader(path);
        return (reader.TotalSamples, reader.Channels, reader.SampleRate,
                reader.Tags.GetTagSingle("LOOPSTART", false), reader.Tags.GetTagSingle("LOOPLENGTH", false));
    }

    [Test]
    public void TheTrimmedPart_IsExported_WithTheLoopTagsCountedFromTheTrim()
    {
        var audio = TestAudio.Tone(seconds: 3);
        var marks = new TrackMarks(TrimStart: 22050, TrimEnd: 110250, LoopStart: 44100, LoopEnd: 88200);

        var ogg = Export(audio, marks);

        Assert.Multiple(() =>
        {
            Assert.That(ogg.Frames, Is.EqualTo(88200), "exactly the trimmed frames, so the loop lands where it was marked");
            Assert.That(ogg.Channels, Is.EqualTo(2));
            Assert.That(ogg.Rate, Is.EqualTo(44100));
            Assert.That(ogg.LoopStart, Is.EqualTo("22050"));
            Assert.That(ogg.LoopLength, Is.EqualTo("44100"));
        });
    }

    [Test]
    public void WithoutALoop_TheFileHasNoLoopTags()
    {
        var ogg = Export(TestAudio.Tone(seconds: 1), TrackMarks.Whole(44100));

        Assert.Multiple(() =>
        {
            Assert.That(ogg.Frames, Is.EqualTo(44100));
            Assert.That(ogg.LoopStart, Is.Null.Or.Empty);
            Assert.That(ogg.LoopLength, Is.Null.Or.Empty);
        });
    }

    [Test]
    public void MonoAt48Kilohertz_IsExported()
    {
        var ogg = Export(TestAudio.Tone(seconds: 1, channels: 1, sampleRate: 48000), TrackMarks.Whole(48000));

        Assert.Multiple(() =>
        {
            Assert.That(ogg.Channels, Is.EqualTo(1));
            Assert.That(ogg.Rate, Is.EqualTo(48000));
            Assert.That(ogg.Frames, Is.EqualTo(48000));
        });
    }

    [Test]
    public void ASoundOneSecondIn_IsOneSecondIn_AndTheEndIsKept()
    {
        const int Rate = 44100;
        var samples = new float[Rate * 2 * 2];
        for (int f = Rate; f < Rate * 2; f++)
            samples[f * 2] = samples[f * 2 + 1] = 0.5f * MathF.Sin(2 * MathF.PI * 440 * (f - Rate) / Rate);

        using var folder = TestAudio.Folder();
        string path = folder.File("track.ogg");
        OggExport.Write(new PcmAudio(samples, 2, Rate), TrackMarks.Whole(Rate * 2), path);

        using var reader = new VorbisReader(path);
        var decoded = new float[samples.Length + 8192];
        int total = 0, read;
        while ((read = reader.ReadSamples(decoded, total, decoded.Length - total)) > 0) total += read;
        int firstLoudFrame = Array.FindIndex(decoded, s => Math.Abs(s) > 0.25f) / 2;

        Assert.Multiple(() =>
        {
            Assert.That(firstLoudFrame, Is.InRange(Rate - 32, Rate + 32), "the tone starts a second in, where it was");
            Assert.That(total / 2, Is.EqualTo(Rate * 2), "every frame decodes, none lost at either end");
        });
    }

    [Test]
    public void MarksWithAProblem_AreRefused_AndNothingIsWritten()
    {
        using var folder = TestAudio.Folder();
        string path = folder.File("track.ogg");

        Assert.Throws<InvalidOperationException>(() =>
            OggExport.Write(TestAudio.Tone(seconds: 1), new TrackMarks(0, 44100, LoopStart: 100), path));
        Assert.That(Directory.EnumerateFileSystemEntries(folder.Path), Is.Empty);
    }
}
