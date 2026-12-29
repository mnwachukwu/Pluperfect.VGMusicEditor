using System.Text.Json.Serialization;

namespace Pluperfect.VGMusicEditor.Audio;

/// <summary>A stretch cut out of a track, from <see cref="Start"/> up to <see cref="End"/>, in frames of the source file.</summary>
public readonly record struct Cut(long Start, long End);

/// <summary>
/// Where a track is cut and where it loops, in frames of the source file. The trim keeps
/// <see cref="TrimStart"/> up to <see cref="TrimEnd"/> less the <see cref="Cuts"/>; the loop plays to <see cref="LoopEnd"/>
/// and goes back to <see cref="LoopStart"/>.
/// </summary>
public sealed record TrackMarks(long TrimStart, long TrimEnd, long? LoopStart = null, long? LoopEnd = null)
{
    /// <summary>The whole track, with no loop.</summary>
    public static TrackMarks Whole(long frames) => new(0, frames);

    /// <summary>The stretches cut out inside the trim, in order.</summary>
    public IReadOnlyList<Cut> Cuts { get; init; } = [];

    [JsonIgnore]
    public bool HasLoop => LoopStart is not null && LoopEnd is not null;

    /// <summary>Where the kept audio ends, so where playing stops when it does not go round: the loop end, or the trim end without a loop.</summary>
    [JsonIgnore]
    public long PlayEnd => LoopStart is not null && LoopEnd is { } end ? end : TrimEnd;

    /// <summary>The stretches of the source kept from the trim start to <see cref="PlayEnd"/>, the cuts taken out.</summary>
    public IEnumerable<(long Start, long End)> Kept()
    {
        long from = TrimStart;
        foreach (var cut in Cuts)
        {
            if (cut.Start >= PlayEnd) break;
            if (cut.Start > from) yield return (from, cut.Start);
            from = Math.Max(from, cut.End);
        }

        if (from < PlayEnd) yield return (from, PlayEnd);
    }

    /// <summary>How many frames are kept: the length of the export.</summary>
    [JsonIgnore]
    public long KeptLength => Kept().Sum(i => i.End - i.Start);

    /// <summary>Where <paramref name="frame"/> of the source lands in the kept audio; a frame in a cut lands where the cut was.</summary>
    public long ToKept(long frame)
    {
        long kept = 0;
        foreach (var (start, end) in Kept())
        {
            if (frame < start) return kept;
            if (frame < end) return kept + frame - start;
            kept += end - start;
        }

        return kept;
    }

    /// <summary>The frame of the source at <paramref name="kept"/> frames into the kept audio.</summary>
    public long ToSource(long kept)
    {
        long seen = 0, last = TrimStart;
        foreach (var (start, end) in Kept())
        {
            if (kept < seen + end - start) return start + Math.Max(0, kept - seen);
            seen += end - start;
            last = end;
        }

        return last;
    }

    /// <summary>What is wrong with these marks for a track of <paramref name="frames"/> frames, or null when nothing is.</summary>
    public string? Problem(long frames)
    {
        if (TrimStart < 0 || TrimEnd > frames) return "The trim runs past the track.";
        if (TrimStart >= TrimEnd) return "The trim start has to come before the trim end.";
        if (LoopStart is null != LoopEnd is null) return "Set both loop marks, or clear the loop.";
        if (LoopStart is { } start && LoopEnd is { } end)
        {
            if (start >= end) return "The loop start has to come before the loop end.";
            if (start < TrimStart || end > TrimEnd) return "The loop has to sit inside the trim.";
        }

        long previous = TrimStart;
        foreach (var cut in Cuts)
        {
            if (cut.Start >= cut.End) return "A cut has to start before it ends.";
            if (cut.Start < TrimStart || cut.End > TrimEnd) return "A cut has to sit inside the trim.";
            if (cut.Start < previous) return "Cuts cannot overlap.";
            if (Inside(cut, LoopStart) || Inside(cut, LoopEnd)) return "A loop mark cannot sit inside a cut.";
            previous = cut.End;
        }

        if (KeptLength == 0) return "The cuts leave nothing to play.";
        if (LoopStart is { } from && LoopEnd is { } to && ToKept(to) == ToKept(from)) return "A cut cannot take out the whole loop.";

        return null;
    }

    /// <summary>Like <see cref="Problem"/>, except a loop with one mark set is allowed while the other is still to come.</summary>
    public string? EditProblem(long frames)
    {
        if (HasLoop) return Problem(frames);
        if ((this with { LoopStart = null, LoopEnd = null }).Problem(frames) is { } problem) return problem;
        return Cuts.Any(i => Inside(i, LoopStart ?? LoopEnd)) ? "A loop mark cannot sit inside a cut." : null;
    }

    /// <summary>The game's LOOPSTART and LOOPLENGTH tags, counted in the kept audio, or null without a loop.</summary>
    public (long Start, long Length)? LoopTags() =>
        LoopStart is { } start && LoopEnd is { } end ? (ToKept(start), ToKept(end) - ToKept(start)) : null;

    public bool Equals(TrackMarks? other) =>
        other is not null && TrimStart == other.TrimStart && TrimEnd == other.TrimEnd && LoopStart == other.LoopStart
        && LoopEnd == other.LoopEnd && Cuts.SequenceEqual(other.Cuts);

    public override int GetHashCode() => HashCode.Combine(TrimStart, TrimEnd, LoopStart, LoopEnd, Cuts.Count);

    private static bool Inside(Cut cut, long? frame) => frame is { } f && f > cut.Start && f < cut.End;
}
