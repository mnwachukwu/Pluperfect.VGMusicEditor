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

    [Test]
    public void TheKeptAudio_RunsFromTheTrimStartToTheLoopEnd_LessTheCuts()
    {
        var marks = new TrackMarks(100, 1000, LoopStart: 500, LoopEnd: 800) { Cuts = [new Cut(200, 300), new Cut(850, 900)] };

        Assert.Multiple(() =>
        {
            Assert.That(marks.Kept(), Is.EqualTo(new[] { (100L, 200L), (300L, 800L) }), "the cut after the loop end is past what plays");
            Assert.That(marks.KeptLength, Is.EqualTo(600));
            Assert.That(marks.ToKept(250), Is.EqualTo(100), "a frame in a cut lands where the cut was");
            Assert.That(marks.ToSource(100), Is.EqualTo(300));
            Assert.That(marks.LoopTags(), Is.EqualTo((300L, 300L)));
        });
    }

    [TestCase(100, 100, null, null, ExpectedResult = "A cut has to start before it ends.")]
    [TestCase(-1, 100, null, null, ExpectedResult = "A cut has to sit inside the trim.")]
    [TestCase(950, 1001, null, null, ExpectedResult = "A cut has to sit inside the trim.")]
    [TestCase(150, 250, null, null, ExpectedResult = "Cuts cannot overlap.")]
    [TestCase(300, 400, 350L, 600L, ExpectedResult = "A loop mark cannot sit inside a cut.")]
    [TestCase(300, 400, 400L, 600L, ExpectedResult = null)]
    [TestCase(300, 400, 300L, 400L, ExpectedResult = "A cut cannot take out the whole loop.")]
    public string? AProblemWithASecondCut(long start, long end, long? loopStart, long? loopEnd) =>
        new TrackMarks(0, 1000, loopStart, loopEnd) { Cuts = [new Cut(100, 200), new Cut(start, end)] }.Problem(frames: 1000);

    [Test]
    public void ALoneLoopMark_CannotSitInsideACut_AndCutsCannotTakeEverything()
    {
        var loneMark = new TrackMarks(0, 1000, LoopStart: 150) { Cuts = [new Cut(100, 200)] };
        var everything = new TrackMarks(0, 1000) { Cuts = [new Cut(0, 1000)] };

        Assert.Multiple(() =>
        {
            Assert.That(loneMark.EditProblem(frames: 1000), Is.EqualTo("A loop mark cannot sit inside a cut."));
            Assert.That(everything.Problem(frames: 1000), Is.EqualTo("The cuts leave nothing to play."));
        });
    }
}
