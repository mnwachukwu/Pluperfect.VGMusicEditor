using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Pluperfect.VGMusicEditor.Audio;
using Pluperfect.VGMusicEditor.Playback;

namespace Pluperfect.VGMusicEditor.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject, IDisposable
{
    /// <summary>How far before the loop's end Hear the Seam starts playing.</summary>
    private static readonly TimeSpan SeamLeadIn = TimeSpan.FromSeconds(3);

    private readonly OpenAlPlayer _player = new();
    private int _loads;

    public ObservableCollection<TrackItem> Tracks { get; } = [];

    /// <summary>Asks for one track; set by the window.</summary>
    public Func<Task<string?>>? PickFile { get; set; }

    /// <summary>Asks for a folder of tracks; set by the window.</summary>
    public Func<Task<string?>>? PickFolder { get; set; }

    /// <summary>Asks a yes or no question; set by the window.</summary>
    public Func<string, Task<bool>>? Confirm { get; set; }

    [ObservableProperty]
    private TrackItem? _selectedTrack;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAudio), nameof(PositionText), nameof(TrimText), nameof(LoopText))]
    [NotifyCanExecuteChangedFor(nameof(PlayCommand), nameof(StopCommand), nameof(SetTrimStartCommand), nameof(SetTrimEndCommand),
                                nameof(ResetTrimCommand), nameof(SetLoopStartCommand), nameof(SetLoopEndCommand), nameof(ExportCommand))]
    private PcmAudio? _audio;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TrimText), nameof(LoopText), nameof(HasLoop))]
    [NotifyCanExecuteChangedFor(nameof(HearSeamCommand), nameof(ClearLoopCommand))]
    private TrackMarks? _marks;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PositionText))]
    private long _playhead;

    [ObservableProperty]
    private bool _isPlaying;

    [ObservableProperty]
    private string _status = "Open a track, or a folder of tracks.";

    public bool HasAudio => Audio is not null;

    public bool HasLoop => Marks is { HasLoop: true };

    public string PositionText => Audio is { } audio
        ? $"{TimeText.WithFrame(audio.TimeOf(Playhead), Playhead)} of {TimeText.Of(audio.Duration)}"
        : "";

    public string TrimText => Audio is { } audio && Marks is { } marks
        ? $"Trim: {TimeText.WithFrame(audio.TimeOf(marks.TrimStart), marks.TrimStart)} to {TimeText.WithFrame(audio.TimeOf(marks.TrimEnd), marks.TrimEnd)}"
        : "";

    public string LoopText => Audio is { } audio && Marks is { } marks
        ? "Loop: " + (marks.LoopStart, marks.LoopEnd) switch
        {
            ({ } start, { } end) => $"{TimeText.WithFrame(audio.TimeOf(start), start)} to {TimeText.WithFrame(audio.TimeOf(end), end)}",
            ({ } start, null) => $"from {TimeText.WithFrame(audio.TimeOf(start), start)}, no end yet",
            (null, { } end) => $"to {TimeText.WithFrame(audio.TimeOf(end), end)}, no start yet",
            _ => "none; the whole track repeats",
        }
        : "";

    partial void OnSelectedTrackChanged(TrackItem? value)
    {
        if (value is not null) _ = LoadAsync(value);
    }

    [RelayCommand]
    private async Task OpenFileAsync()
    {
        if (PickFile is null || await PickFile() is not { } path) return;
        ShowTracks([path]);
    }

    [RelayCommand]
    private async Task OpenFolderAsync()
    {
        if (PickFolder is null || await PickFolder() is not { } folder) return;

        var tracks = AudioFile.InFolder(folder);
        if (tracks.Count == 0)
        {
            Status = "That folder has no MP3 or WAV files.";
            return;
        }

        ShowTracks(tracks);
    }

    [RelayCommand(CanExecute = nameof(HasAudio))]
    private void Play()
    {
        if (Marks is not { } marks) return;
        long from = Playhead >= marks.TrimStart && Playhead < marks.TrimEnd - 1 ? Playhead : marks.TrimStart;
        PlayFrom(from);
    }

    [RelayCommand(CanExecute = nameof(HasAudio))]
    private void Stop()
    {
        _player.Stop();
        IsPlaying = false;
    }

    [RelayCommand(CanExecute = nameof(HasLoop))]
    private void HearSeam()
    {
        if (Audio is not { } audio || Marks is not { LoopStart: { } start, LoopEnd: { } end }) return;
        PlayFrom(Math.Max(start, end - audio.FrameOf(SeamLeadIn)));
    }

    [RelayCommand(CanExecute = nameof(HasAudio))]
    private void SetTrimStart() => ChangeMarks(m => m with { TrimStart = Playhead });

    [RelayCommand(CanExecute = nameof(HasAudio))]
    private void SetTrimEnd() => ChangeMarks(m => m with { TrimEnd = Playhead });

    [RelayCommand(CanExecute = nameof(HasAudio))]
    private void ResetTrim() => ChangeMarks(m => m with { TrimStart = 0, TrimEnd = Audio?.Frames ?? m.TrimEnd });

    [RelayCommand(CanExecute = nameof(HasAudio))]
    private void SetLoopStart() => ChangeMarks(m => m with { LoopStart = Playhead });

    [RelayCommand(CanExecute = nameof(HasAudio))]
    private void SetLoopEnd() => ChangeMarks(m => m with { LoopEnd = Playhead });

    [RelayCommand(CanExecute = nameof(HasLoop))]
    private void ClearLoop() => ChangeMarks(m => m with { LoopStart = null, LoopEnd = null });

    [RelayCommand(CanExecute = nameof(HasAudio))]
    private async Task ExportAsync()
    {
        if (SelectedTrack is not { } track || Audio is not { } audio || Marks is not { } marks) return;
        if (marks.Problem(audio.Frames) is { } problem)
        {
            Status = problem;
            return;
        }

        string to = OutFolder.OggFor(track.FullPath);
        string shown = Path.Combine(OutFolder.Name, Path.GetFileName(to));
        if (File.Exists(to) && (Confirm is null || !await Confirm($"{shown} already exists. Replace it?")))
        {
            Status = $"{shown} was left as it was.";
            return;
        }

        Status = $"Exporting {shown}…";
        try
        {
            await Task.Run(() => OggExport.Write(audio, marks, to));
            Status = $"Exported {shown}.";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Status = $"{shown} could not be written: {e.Message}";
        }
    }

    /// <summary>Moves the play position to <paramref name="frame"/>, and keeps playing from there if it was.</summary>
    public void Seek(long frame)
    {
        if (Audio is not { } audio) return;
        Playhead = Math.Clamp(frame, 0, audio.Frames);
        if (IsPlaying && Marks is { } marks) PlayFrom(Math.Clamp(Playhead, marks.TrimStart, marks.TrimEnd - 1));
    }

    /// <summary>Follows the player; called by the window many times a second.</summary>
    public void Tick()
    {
        if (!IsPlaying) return;
        if (_player.Position is { } position) Playhead = position;
        else IsPlaying = false;
    }

    public void Dispose() => _player.Dispose();

    private void ShowTracks(IReadOnlyList<string> paths)
    {
        Stop();
        Tracks.Clear();
        foreach (string path in paths) Tracks.Add(new TrackItem(path));
        SelectedTrack = Tracks.FirstOrDefault();
    }

    private async Task LoadAsync(TrackItem track)
    {
        int load = ++_loads;
        Stop();
        Status = $"Reading {track.Name}…";

        try
        {
            var audio = await Task.Run(() => AudioFile.Read(track.FullPath));
            if (load != _loads) return;

            var marks = MarksFile.Read(track.FullPath, audio.Frames) ?? TrackMarks.Whole(audio.Frames);
            Audio = audio;
            Marks = marks;
            Playhead = marks.TrimStart;
            Status = $"{track.Name}: {(audio.Channels == 1 ? "mono" : "stereo")}, {audio.SampleRate:N0} Hz, {TimeText.Of(audio.Duration)}.";
            LoadPlayer(resume: false);
        }
        // A decoder can fail on a damaged file in any number of ways.
#pragma warning disable CA1031
        catch (Exception e)
#pragma warning restore CA1031
        {
            if (load != _loads) return;
            Audio = null;
            Marks = null;
            Status = $"{track.Name} could not be read: {e.Message}";
        }
    }

    private void ChangeMarks(Func<TrackMarks, TrackMarks> change)
    {
        if (SelectedTrack is not { } track || Audio is not { } audio || Marks is not { } marks) return;

        var changed = change(marks);
        if (changed.EditProblem(audio.Frames) is { } problem)
        {
            Status = problem;
            return;
        }

        Marks = changed;
        try
        {
            MarksFile.Write(track.FullPath, changed);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Status = $"The marks could not be saved: {e.Message}";
        }

        LoadPlayer(resume: IsPlaying);
    }

    private void LoadPlayer(bool resume)
    {
        if (Audio is not { } audio || Marks is not { } marks) return;
        try
        {
            // The player hears only a finished loop.
            _player.Load(audio, marks.HasLoop ? marks : marks with { LoopStart = null, LoopEnd = null });
            if (resume) _player.Play(Playhead);
            else IsPlaying = false;
        }
        catch (Exception e) when (e is InvalidOperationException or DllNotFoundException)
        {
            IsPlaying = false;
            Status = e.Message;
        }
    }

    private void PlayFrom(long frame)
    {
        try
        {
            _player.Play(frame);
            Playhead = frame;
            IsPlaying = true;
        }
        catch (InvalidOperationException e)
        {
            IsPlaying = false;
            Status = e.Message;
        }
    }
}
