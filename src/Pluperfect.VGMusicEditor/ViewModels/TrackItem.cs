namespace Pluperfect.VGMusicEditor.ViewModels;

/// <summary>A source file in the track list.</summary>
public sealed record TrackItem(string FullPath)
{
    public string Name => Path.GetFileName(FullPath);
}
