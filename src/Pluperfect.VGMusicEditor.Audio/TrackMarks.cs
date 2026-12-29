using System.Text.Json.Serialization;

namespace Pluperfect.VGMusicEditor.Audio;

/// <summary>
/// Where a track is cut and where it loops, in frames of the source file. The trim keeps
/// <see cref="TrimStart"/> up to <see cref="TrimEnd"/>; the loop plays to <see cref="LoopEnd"/> and goes back to <see cref="LoopStart"/>.
/// </summary>
public sealed record TrackMarks(long TrimStart, long TrimEnd, long? LoopStart = null, long? LoopEnd = null)
{
    /// <summary>The whole track, with no loop.</summary>
    public static TrackMarks Whole(long frames) => new(0, frames);

    [JsonIgnore]
    public bool HasLoop => LoopStart is not null && LoopEnd is not null;

    [JsonIgnore]
    public long Length => TrimEnd - TrimStart;

    /// <summary>Where playing stops when it does not go round: the loop end, or the trim end without a loop.</summary>
    [JsonIgnore]
    public long PlayEnd => LoopStart is not null && LoopEnd is { } end ? end : TrimEnd;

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

        return null;
    }

    /// <summary>Like <see cref="Problem"/>, except a loop with one mark set is allowed while the other is still to come.</summary>
    public string? EditProblem(long frames) => (HasLoop ? this : this with { LoopStart = null, LoopEnd = null }).Problem(frames);

    /// <summary>The game's LOOPSTART and LOOPLENGTH tags, counted from the trim start, or null without a loop.</summary>
    public (long Start, long Length)? LoopTags() =>
        LoopStart is { } start && LoopEnd is { } end ? (start - TrimStart, end - start) : null;
}
