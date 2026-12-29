using NVorbis;

namespace Pluperfect.VGMusicEditor.Audio;

/// <summary>Reading an OGG Vorbis track and the loop its tags give it.</summary>
public static class OggFile
{
    public static PcmAudio Read(string path)
    {
        using var ogg = new VorbisReader(path);
        int channels = ogg.Channels;
        var samples = new float[Math.Max(ogg.TotalSamples, ogg.SampleRate) * channels];
        int filled = 0, read;

        while ((read = ogg.ReadSamples(samples, filled, Math.Min(samples.Length - filled, ogg.SampleRate * channels))) > 0)
        {
            filled += read;
            if (filled == samples.Length) Array.Resize(ref samples, samples.Length * 2);
        }

        Array.Resize(ref samples, filled);
        return new PcmAudio(samples, channels, ogg.SampleRate);
    }

    /// <summary>The whole track, looping where its tags say: PokéStory's <c>MusicFile.LoopRegion</c>, with no loop for a missing or unusable LOOPSTART.</summary>
    public static TrackMarks LoopMarks(string path, long frames)
    {
        using var ogg = new VorbisReader(path);
        long start = Frame(ogg.Tags.GetTagSingle("LOOPSTART", false));
        if (start < 0 || start >= frames) return TrackMarks.Whole(frames);

        long length = Frame(ogg.Tags.GetTagSingle("LOOPLENGTH", false));
        long end = length > 0 ? start + length : Frame(ogg.Tags.GetTagSingle("LOOPEND", false));
        return new TrackMarks(0, frames, start, end > start ? Math.Min(end, frames) : frames);
    }

    private static long Frame(string? tag) => long.TryParse(tag, out long v) && v >= 0 ? v : -1;
}
