using Pluperfect.VGMusicEditor.Audio;

namespace Pluperfect.VGMusicEditor.Tests;

[TestFixture]
public class TrackMarksTests
{
    [Test]
    public void TheLoopTags_CountFromTheTrimStart()
    {
        var marks = new TrackMarks(TrimStart: 1000, TrimEnd: 90000, LoopStart: 5000, LoopEnd: 80000);

        Assert.That(marks.LoopTags(), Is.EqualTo((4000L, 75000L)));
    }

    [Test]
    public void WithoutALoop_ThereAreNoTags()
    {
        Assert.That(TrackMarks.Whole(1000).LoopTags(), Is.Null);
    }

    [TestCase(0, 1000, null, null, ExpectedResult = null)]
    [TestCase(0, 1001, null, null, ExpectedResult = "The trim runs past the track.")]
    [TestCase(500, 500, null, null, ExpectedResult = "The trim start has to come before the trim end.")]
    [TestCase(0, 1000, 100, null, ExpectedResult = "Set both loop marks, or clear the loop.")]
    [TestCase(0, 1000, 600, 600, ExpectedResult = "The loop start has to come before the loop end.")]
    [TestCase(200, 1000, 100, 900, ExpectedResult = "The loop has to sit inside the trim.")]
    [TestCase(0, 800, 100, 900, ExpectedResult = "The loop has to sit inside the trim.")]
    [TestCase(100, 900, 100, 900, ExpectedResult = null)]
    public string? Problem(long trimStart, long trimEnd, long? loopStart, long? loopEnd) =>
        new TrackMarks(trimStart, trimEnd, loopStart, loopEnd).Problem(frames: 1000);
}
