using NLayer;

namespace Pluperfect.VGMusicEditor.Audio;

/// <summary>The source files the editor opens: MP3, WAV, and OGG.</summary>
public static class AudioFile
{
    public static IReadOnlyList<string> Extensions { get; } = [".mp3", ".wav", ".ogg"];

    public static bool IsSupported(string path) =>
        Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    /// <summary>The supported files in <paramref name="folder"/> and every folder under it but the <c>out</c> folders, by path.</summary>
    public static IReadOnlyList<string> InFolder(string folder) =>
        [.. Walk(folder).Where(IsSupported).Order(StringComparer.OrdinalIgnoreCase)];

    private static IEnumerable<string> Walk(string folder) =>
        Directory.EnumerateFiles(folder).Concat(
            Directory.EnumerateDirectories(folder)
                     .Where(i => !Path.GetFileName(i).Equals(OutFolder.Name, StringComparison.OrdinalIgnoreCase))
                     .SelectMany(Walk));

    public static PcmAudio Read(string path) => Path.GetExtension(path).ToUpperInvariant() switch
    {
        ".MP3" => ReadMp3(path),
        ".WAV" => WavFile.Read(path),
        ".OGG" => OggFile.Read(path),
        _ => throw new InvalidDataException($"{Path.GetFileName(path)} is not an MP3, a WAV, or an OGG."),
    };

    public static bool IsOgg(string path) => Path.GetExtension(path).Equals(".ogg", StringComparison.OrdinalIgnoreCase);

    /// <summary>The marks a track opens with when it has none saved: an OGG's own loop, or the whole track.</summary>
    public static TrackMarks Marks(string path, long frames) => IsOgg(path) ? OggFile.LoopMarks(path, frames) : TrackMarks.Whole(frames);

    private static PcmAudio ReadMp3(string path)
    {
        using var mp3 = new MpegFile(path);
        int channels = mp3.Channels;
        var samples = new float[mp3.SampleRate * channels * 60];
        int filled = 0, read;

        while ((read = mp3.ReadSamples(samples, filled, Math.Min(samples.Length - filled, mp3.SampleRate * channels))) > 0)
        {
            filled += read;
            if (filled == samples.Length) Array.Resize(ref samples, samples.Length * 2);
        }

        Array.Resize(ref samples, filled);
        return new PcmAudio(samples, channels, mp3.SampleRate);
    }
}
