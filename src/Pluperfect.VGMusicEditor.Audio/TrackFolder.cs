namespace Pluperfect.VGMusicEditor.Audio;

/// <summary>A folder holding tracks: its path from the folder opened, empty for that folder itself, and its files.</summary>
public sealed record TrackFolder(string RelativePath, IReadOnlyList<string> Files);
