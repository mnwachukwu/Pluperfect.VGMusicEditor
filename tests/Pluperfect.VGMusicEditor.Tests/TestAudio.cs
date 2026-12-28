using Pluperfect.VGMusicEditor.Audio;

namespace Pluperfect.VGMusicEditor.Tests;

internal static class TestAudio
{
    /// <summary>A 440 Hz tone at half volume.</summary>
    public static PcmAudio Tone(double seconds, int channels = 2, int sampleRate = 44100)
    {
        int frames = (int)(seconds * sampleRate);
        var samples = new float[frames * channels];
        for (int f = 0; f < frames; f++)
        {
            float s = 0.5f * MathF.Sin(2 * MathF.PI * 440 * f / sampleRate);
            for (int c = 0; c < channels; c++) samples[f * channels + c] = s;
        }

        return new PcmAudio(samples, channels, sampleRate);
    }

    /// <summary>A folder under the system's temp folder, deleted by <see cref="IDisposable.Dispose"/>.</summary>
    public static TempFolder Folder() => new();

    public static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);
}

internal sealed class TempFolder : IDisposable
{
    public TempFolder() => Directory.CreateDirectory(Path);

    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "vgmusiceditor-tests", Guid.NewGuid().ToString("N"));

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose() => Directory.Delete(Path, recursive: true);
}
