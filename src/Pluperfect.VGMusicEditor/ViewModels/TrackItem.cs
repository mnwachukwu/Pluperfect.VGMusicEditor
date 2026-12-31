namespace Pluperfect.VGMusicEditor.ViewModels;

/// <summary>A source file in the track list, named by its path from the folder opened.</summary>
public sealed record TrackItem(string FullPath, string Name)
{
    public string FileName => Path.GetFileName(Name);
}
