using System.Text.Json;

namespace Pluperfect.VGMusicEditor.Audio;

/// <summary>A track's marks, kept in <c>out/marks</c> so they survive closing the editor.</summary>
public static class MarksFile
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    /// <summary>The saved marks, or null when there are none or they do not fit a track of <paramref name="frames"/> frames.</summary>
    public static TrackMarks? Read(string track, long frames)
    {
        string path = OutFolder.MarksFor(track);
        if (!File.Exists(path)) return null;

        try
        {
            var marks = JsonSerializer.Deserialize<TrackMarks>(File.ReadAllBytes(path), Json);
            return marks?.EditProblem(frames) is null ? marks : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static void Write(string track, TrackMarks marks) =>
        SafeFile.Write(OutFolder.MarksFor(track), stream => JsonSerializer.Serialize(stream, marks, Json));
}
