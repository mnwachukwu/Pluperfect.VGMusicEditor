using System.Globalization;
using OggVorbisEncoder;

namespace Pluperfect.VGMusicEditor.Audio;

/// <summary>Writes the kept part of a track, through the loop end, as an OGG Vorbis file with the loop tags PokéStory reads.</summary>
public static class OggExport
{
    /// <summary>Vorbis quality 5, about 160 kbps for stereo.</summary>
    public const float Quality = 0.5f;

    private const int BlockFrames = 1024;

    public static void Write(PcmAudio audio, TrackMarks marks, string path) =>
        SafeFile.Write(path, stream => Write(audio, marks, stream));

    /// <summary>Exports <paramref name="source"/>; an OGG with no trim and no cuts keeps its audio, tail included, and takes the new loop tags.</summary>
    public static void Write(string source, PcmAudio audio, TrackMarks marks, string path)
    {
        ArgumentNullException.ThrowIfNull(audio);
        ArgumentNullException.ThrowIfNull(marks);
        if (marks.Problem(audio.Frames) is { } problem) throw new InvalidOperationException(problem);

        if (AudioFile.IsOgg(source) && marks.TrimStart == 0 && marks.TrimEnd == audio.Frames && marks.Cuts.Count == 0
            && OggRetag.Retagged(File.ReadAllBytes(source), marks.LoopTags()) is { } retagged)
        {
            SafeFile.Write(path, stream => stream.Write(retagged));
            return;
        }

        Write(audio, marks, path);
    }

    public static void Write(PcmAudio audio, TrackMarks marks, Stream output)
    {
        ArgumentNullException.ThrowIfNull(audio);
        ArgumentNullException.ThrowIfNull(marks);
        if (marks.Problem(audio.Frames) is { } problem) throw new InvalidOperationException(problem);

        var info = VorbisInfo.InitVariableBitRate(audio.Channels, audio.SampleRate, Quality);
        var ogg = new OggStream(Random.Shared.Next());

        var comments = new Comments();
        if (marks.LoopTags() is { } loop)
        {
            comments.AddTag("LOOPSTART", loop.Start.ToString(CultureInfo.InvariantCulture));
            comments.AddTag("LOOPLENGTH", loop.Length.ToString(CultureInfo.InvariantCulture));
        }

        ogg.PacketIn(HeaderPacketBuilder.BuildInfoPacket(info));
        ogg.PacketIn(HeaderPacketBuilder.BuildCommentsPacket(comments));
        ogg.PacketIn(HeaderPacketBuilder.BuildBooksPacket(info));
        // The audio starts on a page of its own.
        Flush(ogg, output, force: true);

        var state = ProcessingState.Create(info);
        var block = new float[audio.Channels][];
        for (int c = 0; c < audio.Channels; c++) block[c] = new float[BlockFrames];

        // OggVorbisEncoder 1.2.2 drops the first half long block it is given, so that much silence goes first.
        for (int lead = info.CodecSetup.BlockSizes[1] / 2; lead > 0; lead -= BlockFrames)
        {
            state.WriteData(block, Math.Min(BlockFrames, lead), 0);
            Drain(state, ogg, output);
        }

        foreach (var (start, end) in marks.Kept())
        {
            for (long frame = start; frame < end; frame += BlockFrames)
            {
                int count = (int)Math.Min(BlockFrames, end - frame);
                for (int i = 0; i < count; i++)
                {
                    long at = (frame + i) * audio.Channels;
                    for (int c = 0; c < audio.Channels; c++) block[c][i] = audio.Samples[at + c];
                }

                state.WriteData(block, count, 0);
                Drain(state, ogg, output);
            }
        }

        state.WriteEndOfStream();
        Drain(state, ogg, output);
        Flush(ogg, output, force: true);
    }

    private static void Drain(ProcessingState state, OggStream ogg, Stream output)
    {
        while (!ogg.Finished && state.PacketOut(out var packet))
        {
            ogg.PacketIn(packet);
            Flush(ogg, output, force: false);
        }
    }

    private static void Flush(OggStream ogg, Stream output, bool force)
    {
        while (ogg.PageOut(out var page, force))
        {
            output.Write(page.Header, 0, page.Header.Length);
            output.Write(page.Body, 0, page.Body.Length);
        }
    }
}
