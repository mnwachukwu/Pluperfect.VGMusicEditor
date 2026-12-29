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
    public void ACutAdded_JoinsTheCutsItOverlapsOrTouches_AndKeepsThemInOrder()
    {
        var marks = new TrackMarks(0, 1000) { Cuts = [new Cut(100, 200), new Cut(300, 400)] };

        Assert.Multiple(() =>
        {
            Assert.That(marks.WithCut(new Cut(150, 300)).Cuts, Is.EqualTo(new[] { new Cut(100, 400) }));
            Assert.That(marks.WithCut(new Cut(500, 600)).WithCut(new Cut(0, 50)).Cuts,
                        Is.EqualTo(new[] { new Cut(0, 50), new Cut(100, 200), new Cut(300, 400), new Cut(500, 600) }));
        });
    }

    private static readonly TrackMarks Marked = new(100, 1000, LoopStart: 300, LoopEnd: 800) { Cuts = [new Cut(400, 500)] };

    [TestCase(LoopMark.Start, 450, ExpectedResult = 400)]
    [TestCase(LoopMark.Start, 900, ExpectedResult = 400)]
    [TestCase(LoopMark.Start, 0, ExpectedResult = 100)]
    [TestCase(LoopMark.End, 450, ExpectedResult = 500)]
    [TestCase(LoopMark.End, 2000, ExpectedResult = 1000)]
    public long? ADraggedLoopMark_StopsAtTheTrim_AndTheCutBesideIt(LoopMark mark, long frame)
    {
        var dragged = Marked.LoopMarkDraggedTo(mark, frame, frames: 1000);
        return mark == LoopMark.Start ? dragged?.LoopStart : dragged?.LoopEnd;
    }

    [TestCase(true, 900, ExpectedResult = 800)]
    [TestCase(true, 350, ExpectedResult = 401)]
    [TestCase(false, 100, ExpectedResult = 300)]
    public long? ADraggedCutEdge_StopsAtTheLoopMarks_AndItsOtherEdge(bool end, long frame)
    {
        var cut = Marked.CutEdgeDraggedTo(0, end, frame, frames: 1000)?.Cuts[0];
        return end ? cut?.End : cut?.Start;
    }

    [TestCase(false, 900, ExpectedResult = 300)]
    [TestCase(true, 0, ExpectedResult = 800)]
    [TestCase(true, 5000, ExpectedResult = 2000)]
    public long? ADraggedTrimEdge_StopsAtTheTracksEdge_AndTheFirstLineInside(bool end, long frame)
    {
        var dragged = Marked.TrimEdgeDraggedTo(end, frame, frames: 2000);
        return end ? dragged?.TrimEnd : dragged?.TrimStart;
    }

    [Test]
    public void ADraggedLine_StopsOneFrameShort_OfLeavingNothingOfTheLoop_OrNothingToPlay()
    {
        var loopFromACut = new TrackMarks(0, 1000, LoopStart: 300, LoopEnd: 800) { Cuts = [new Cut(300, 400)] };
        var cutFromTheStart = new TrackMarks(0, 1000) { Cuts = [new Cut(0, 500)] };

        Assert.Multiple(() =>
        {
            Assert.That(loopFromACut.CutEdgeDraggedTo(0, end: true, 900, frames: 1000)?.Cuts[0].End, Is.EqualTo(799));
            Assert.That(cutFromTheStart.TrimEdgeDraggedTo(end: true, 0, frames: 1000)?.TrimEnd, Is.EqualTo(501));
        });
    }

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
