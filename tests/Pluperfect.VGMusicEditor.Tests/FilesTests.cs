using Pluperfect.VGMusicEditor.Audio;

namespace Pluperfect.VGMusicEditor.Tests;

[TestFixture]
public class FilesTests
{
    [Test]
    public void TheOggAndTheMarks_GoInAnOutFolderBesideTheTrack()
    {
        string track = Path.Combine(Path.GetTempPath(), "music", "Route 1.mp3");
        string outFolder = Path.Combine(Path.GetTempPath(), "music", "out");

        Assert.Multiple(() =>
        {
            Assert.That(OutFolder.Of(track), Is.EqualTo(outFolder));
            Assert.That(OutFolder.OggFor(track), Is.EqualTo(Path.Combine(outFolder, "Route 1.ogg")));
            Assert.That(OutFolder.MarksFor(track), Is.EqualTo(Path.Combine(outFolder, "marks", "Route 1.mp3.json")));
        });
    }

    [Test]
    public void Marks_RoundTrip_ThroughOutMarks()
    {
        using var folder = TestAudio.Folder();
        string track = folder.File("theme.wav");
        var marks = new TrackMarks(10, 900, 100, 800) { Cuts = [new Cut(20, 50), new Cut(850, 870)] };

        MarksFile.Write(track, marks);

        Assert.Multiple(() =>
        {
            Assert.That(File.Exists(Path.Combine(folder.Path, "out", "marks", "theme.wav.json")), Is.True);
            Assert.That(MarksFile.Read(track, frames: 1000), Is.EqualTo(marks));
        });
    }

    [Test]
    public void MarksWithAnUnfinishedLoop_AreKept()
    {
        using var folder = TestAudio.Folder();
        string track = folder.File("theme.mp3");
        var marks = new TrackMarks(10, 900, LoopStart: 100);

        MarksFile.Write(track, marks);

        Assert.That(MarksFile.Read(track, frames: 1000), Is.EqualTo(marks));
    }

    [Test]
    public void SavedMarksThatDoNotFitTheTrack_OrAreDamaged_AreNotUsed()
    {
        using var folder = TestAudio.Folder();
        string track = folder.File("theme.wav");
        MarksFile.Write(track, new TrackMarks(0, 900));

        Assert.That(MarksFile.Read(track, frames: 500), Is.Null);

        File.WriteAllText(OutFolder.MarksFor(track), "{ not json");
        Assert.That(MarksFile.Read(track, frames: 1000), Is.Null);
    }

    [Test]
    public void AFailedWrite_LeavesTheOldFile_AndNoTempFile()
    {
        using var folder = TestAudio.Folder();
        string path = folder.File("keep.txt");
        File.WriteAllText(path, "old");

        Assert.Throws<InvalidOperationException>(() => SafeFile.Write(path, stream =>
        {
            stream.WriteByte(1);
            throw new InvalidOperationException("partway");
        }));

        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllText(path), Is.EqualTo("old"));
            Assert.That(Directory.GetFiles(folder.Path), Has.Length.EqualTo(1));
        });
    }

    [Test]
    public void AFolder_ListsItsMp3WavAndOggFiles_UnderTheFolderEachSitsIn_ByNameWithoutTheIndex_LeavingOutEveryOutFolder()
    {
        using var folder = TestAudio.Folder();
        string[] files =
        [
            "b.WAV", "a.mp3", "c.ogg", "notes.txt", Path.Combine("2_inner", "14_D.mp3"), Path.Combine("2_inner", "2_e.wav"),
            Path.Combine("2_inner", "c.wav"), Path.Combine("2_inner", "1_deeper", "f.wav"), Path.Combine("10_alpha", "g.mp3"),
            Path.Combine("inner 2", "h.mp3"), Path.Combine("1_zeta", "i.mp3"), Path.Combine("empty", "notes.txt"),
            Path.Combine("out", "a.ogg"), Path.Combine("2_inner", "out", "d.ogg"),
        ];

        foreach (string name in files)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(folder.File(name))!);
            File.WriteAllText(folder.File(name), "");
        }

        Assert.That(AudioFile.ByFolder(folder.Path).Select(i => $"{i.RelativePath}: {string.Join(", ", i.Files.Select(Path.GetFileName))}"),
                    Is.EqualTo(new[]
                    {
                        ": a.mp3, b.WAV, c.ogg",
                        "10_alpha: g.mp3",
                        "2_inner: c.wav, 14_D.mp3, 2_e.wav",
                        $"{Path.Combine("2_inner", "1_deeper")}: f.wav",
                        "inner 2: h.mp3",
                        "1_zeta: i.mp3",
                    }));
    }

    [Test]
    public void AnMp3_IsDecoded()
    {
        var audio = AudioFile.Read(TestAudio.Fixture("sine-1s.mp3"));

        Assert.Multiple(() =>
        {
            Assert.That(audio.SampleRate, Is.EqualTo(44100));
            Assert.That(audio.Channels, Is.EqualTo(2));
            // An MP3 decodes with padding added by its encoder.
            Assert.That(audio.Frames, Is.InRange(44100, 44100 + 4608));
            Assert.That(audio.Samples.Max(), Is.EqualTo(0.0843f).Within(0.0005f), "the peak ffmpeg decodes this file to");
        });
    }
}
