namespace Pluperfect.VGMusicEditor.Audio;

/// <summary>Decoded audio: interleaved samples from -1 to 1, one per channel in each frame.</summary>
public sealed class PcmAudio
{
    public PcmAudio(float[] samples, int channels, int sampleRate)
    {
        ArgumentNullException.ThrowIfNull(samples);
        if (channels is < 1 or > 2) throw new InvalidDataException($"The track has {channels} channels; only mono and stereo are supported.");
        if (sampleRate <= 0) throw new InvalidDataException("The track has no sample rate.");
        if (samples.Length < channels) throw new InvalidDataException("The track holds no audio.");

        Samples = samples.Length % channels == 0 ? samples : samples[..^(samples.Length % channels)];
        Channels = channels;
        SampleRate = sampleRate;
    }

    public float[] Samples { get; }
    public int Channels { get; }
    public int SampleRate { get; }

    /// <summary>The number of frames: one sample from every channel.</summary>
    public long Frames => Samples.Length / Channels;

    public TimeSpan Duration => TimeOf(Frames);

    public TimeSpan TimeOf(long frame) => TimeSpan.FromSeconds((double)frame / SampleRate);

    public long FrameOf(TimeSpan time) => Math.Clamp((long)Math.Round(time.TotalSeconds * SampleRate), 0, Frames);
}
