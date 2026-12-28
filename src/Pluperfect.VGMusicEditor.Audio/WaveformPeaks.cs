namespace Pluperfect.VGMusicEditor.Audio;

/// <summary>The lowest and highest sample in each column of a waveform drawing, across every channel.</summary>
public static class WaveformPeaks
{
    /// <summary>
    /// One (min, max) per column, the first covering <paramref name="firstFrame"/> onward, each <paramref name="framesPerColumn"/> wide.
    /// A column past the end of the track is (0, 0).
    /// </summary>
    public static (float Min, float Max)[] Of(PcmAudio audio, double firstFrame, double framesPerColumn, int columns)
    {
        ArgumentNullException.ThrowIfNull(audio);
        var peaks = new (float Min, float Max)[Math.Max(0, columns)];

        for (int col = 0; col < peaks.Length; col++)
        {
            long from = (long)Math.Floor(firstFrame + col * framesPerColumn);
            long to = Math.Max(from + 1, (long)Math.Floor(firstFrame + (col + 1) * framesPerColumn));
            from = Math.Max(0, from);
            to = Math.Min(audio.Frames, to);
            if (from >= to) continue;

            float min = float.MaxValue, max = float.MinValue;
            for (long i = from * audio.Channels; i < to * audio.Channels; i++)
            {
                float s = audio.Samples[i];
                if (s < min) min = s;
                if (s > max) max = s;
            }

            peaks[col] = (min, max);
        }

        return peaks;
    }
}
