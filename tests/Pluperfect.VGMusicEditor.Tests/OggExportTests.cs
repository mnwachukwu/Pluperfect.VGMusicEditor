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
    public void TheTrimmedPart_IsExported_ThroughTheLoopEnd_WithTheLoopTagsCountedFromTheTrim()
    {
        var audio = TestAudio.Tone(seconds: 3);
        var marks = new TrackMarks(TrimStart: 22050, TrimEnd: 110250, LoopStart: 44100, LoopEnd: 88200);

        var ogg = Export(audio, marks);

        Assert.Multiple(() =>
        {
            Assert.That(ogg.Frames, Is.EqualTo(66150), "from the trim start to the loop end, so the loop lands where it was marked");
            Assert.That(ogg.Channels, Is.EqualTo(2));
            Assert.That(ogg.Rate, Is.EqualTo(44100));
            Assert.That(ogg.LoopStart, Is.EqualTo("22050"));
            Assert.That(ogg.LoopLength, Is.EqualTo("44100"));
        });
    }

    [Test]
    public void ACut_IsLeftOut_AndALoopAfterIt_MovesUpToMatch()
    {
        var audio = TestAudio.Tone(seconds: 3);
        var marks = new TrackMarks(TrimStart: 0, TrimEnd: 132300, LoopStart: 66150, LoopEnd: 110250) { Cuts = [new Cut(22050, 44100)] };

        var ogg = Export(audio, marks);

        Assert.Multiple(() =>
        {
            Assert.That(ogg.Frames, Is.EqualTo(88200), "the loop end less the cut");
            Assert.That(ogg.LoopStart, Is.EqualTo("44100"));
            Assert.That(ogg.LoopLength, Is.EqualTo("44100"));
        });
    }

    [Test]
    public void ALoopStartWhereTheKeptAudioBegins_IsTheExportsFirstFrame_WhetherATrimOrACutTookTheBeginning()
    {
        var audio = TestAudio.Tone(seconds: 2);
        var trimmed = Export(audio, new TrackMarks(TrimStart: 22050, TrimEnd: 88200, LoopStart: 22050, LoopEnd: 66150));
        var cut = Export(audio, new TrackMarks(TrimStart: 0, TrimEnd: 88200, LoopStart: 22050, LoopEnd: 66150) { Cuts = [new Cut(0, 22050)] });

        Assert.Multiple(() =>
        {
            Assert.That((trimmed.Frames, trimmed.LoopStart, trimmed.LoopLength), Is.EqualTo((44100L, "0", "44100")), "the beginning trimmed");
            Assert.That((cut.Frames, cut.LoopStart, cut.LoopLength), Is.EqualTo((44100L, "0", "44100")), "the beginning cut");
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

    // ── An OGG as the source ──────────────────────────────────────────────────

    [Test]
    public void AnOggWithLoopTags_OpensWithThatLoop()
    {
        using var folder = TestAudio.Folder();
        string path = folder.File("theme.ogg");
        OggExport.Write(TestAudio.Tone(seconds: 2), new TrackMarks(0, 88200, LoopStart: 22050, LoopEnd: 66150), path);

        var audio = AudioFile.Read(path);

        Assert.That(AudioFile.Marks(path, audio.Frames), Is.EqualTo(new TrackMarks(0, audio.Frames, 22050, 66150)));
    }

    [Test]
    public void AnUntrimmedOgg_KeepsItsAudio_AndTakesTheNewLoop_WhileATrimmedOrCutOneIsEncodedAgain()
    {
        using var folder = TestAudio.Folder();
        string source = folder.File("theme.ogg");
        OggExport.Write(TestAudio.Tone(seconds: 2), new TrackMarks(0, 88200, LoopStart: 22050, LoopEnd: 66150), source);
        var audio = AudioFile.Read(source);

        string kept = folder.File("kept.ogg");
        OggExport.Write(source, audio, new TrackMarks(0, audio.Frames, 11025, 44100), kept);
        string trimmed = folder.File("trimmed.ogg");
        OggExport.Write(source, audio, new TrackMarks(4410, audio.Frames), trimmed);
        string cut = folder.File("cut.ogg");
        OggExport.Write(source, audio, new TrackMarks(0, audio.Frames) { Cuts = [new Cut(4410, 8820)] }, cut);

        using var tags = new VorbisReader(kept);
        Assert.Multiple(() =>
        {
            Assert.That(AudioFile.Read(kept).Samples, Is.EqualTo(audio.Samples), "the same audio, not encoded again");
            Assert.That((tags.Tags.GetTagSingle("LOOPSTART", false), tags.Tags.GetTagSingle("LOOPLENGTH", false)), Is.EqualTo(("11025", "33075")));
            Assert.That(AudioFile.Read(trimmed).Frames, Is.EqualTo(audio.Frames - 4410), "the trim needs the encoder");
            Assert.That(AudioFile.Read(cut).Frames, Is.EqualTo(audio.Frames - 4410), "so does a cut");
        });
    }
}
