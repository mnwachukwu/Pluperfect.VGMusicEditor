namespace Pluperfect.VGMusicEditor.ViewModels;

/// <summary>A folder's header in the track list, and the tracks under it.</summary>
public sealed record TrackFolderItem(string Header, IReadOnlyList<TrackItem> Tracks);
