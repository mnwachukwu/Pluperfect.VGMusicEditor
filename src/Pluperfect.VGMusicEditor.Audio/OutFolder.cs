namespace Pluperfect.VGMusicEditor.Audio;

/// <summary>Where a track's exported OGG and its saved marks go: an <c>out</c> folder beside the track.</summary>
public static class OutFolder
{
    public const string Name = "out";
    public const string MarksName = "marks";

    public static string Of(string track) => Path.Combine(Folder(track), Name);

    public static string OggFor(string track) => Path.Combine(Of(track), Path.GetFileNameWithoutExtension(track) + ".ogg");

    /// <summary>Keeps the source's extension, so an MP3 and a WAV of the same name keep separate marks.</summary>
    public static string MarksFor(string track) => Path.Combine(Of(track), MarksName, Path.GetFileName(track) + ".json");

    private static string Folder(string track) =>
        Path.GetDirectoryName(Path.GetFullPath(track)) ?? throw new ArgumentException("The track has no folder.", nameof(track));
}
