using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Pluperfect.VGMusicEditor.Audio;
using Pluperfect.VGMusicEditor.Playback;

namespace Pluperfect.VGMusicEditor.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject, IDisposable
{
    /// <summary>How far before the loop's end, or the track's, Hear the Seam starts playing.</summary>
    private static readonly TimeSpan SeamLeadIn = TimeSpan.FromSeconds(3);

    private readonly OpenAlPlayer _player = new();
    private int _loads;
    private bool _scrubbing;
    private bool _resumeAfterScrub;
    private bool _markMoved;

    public ObservableCollection<TrackItem> Tracks { get; } = [];

    /// <summary>Asks for one track; set by the window.</summary>
    public Func<Task<string?>>? PickFile { get; set; }

    /// <summary>Asks for a folder of tracks; set by the window.</summary>
    public Func<Task<string?>>? PickFolder { get; set; }

    /// <summary>Asks a yes or no question; set by the window.</summary>
    public Func<string, Task<bool>>? Confirm { get; set; }

    /// <summary>Puts text on the clipboard; set by the window.</summary>
    public Func<string, Task>? CopyText { get; set; }

    [ObservableProperty]
    private TrackItem? _selectedTrack;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAudio), nameof(PositionText), nameof(TrimText), nameof(LoopText))]
    [NotifyCanExecuteChangedFor(nameof(PlayStopCommand), nameof(RewindCommand), nameof(HearSeamCommand), nameof(GoToCommand),
                                nameof(CopyTimeCommand), nameof(SetTrimStartCommand), nameof(SetTrimEndCommand), nameof(ResetTrimCommand),
                                nameof(SetCutStartCommand), nameof(SetCutEndCommand),
                                nameof(SetLoopStartCommand), nameof(SetLoopEndCommand), nameof(ExportCommand))]
    private PcmAudio? _audio;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TrimText), nameof(CutText), nameof(LoopText), nameof(HasCuts), nameof(HasLoop), nameof(HasLoopStart),
                              nameof(HasLoopEnd), nameof(HasLoopMark))]
    [NotifyCanExecuteChangedFor(nameof(ClearCutsCommand), nameof(ClearLoopStartCommand), nameof(ClearLoopEndCommand), nameof(ClearLoopCommand))]
    private TrackMarks? _marks;

    /// <summary>A cut start waiting for Set Cut End.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CutText), nameof(HasCuts))]
    [NotifyCanExecuteChangedFor(nameof(ClearCutsCommand))]
    private long? _cutStart;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PositionText))]
    private long _playhead;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlayStopText))]
    private bool _isPlaying;

    public string PlayStopText => IsPlaying ? "Stop" : "Play";

    /// <summary>Whether playing goes back to the loop start, or the trim start without a loop, instead of stopping.</summary>
    [ObservableProperty]
    private bool _repeat;

    /// <summary>Whether playing follows the loop marks; without it the whole trimmed track plays.</summary>
    [ObservableProperty]
    private bool _loop = true;

    /// <summary>Whether playing starts and stops at the trim marks; without it the whole file plays.</summary>
    [ObservableProperty]
    private bool _preview;

    /// <summary>The time typed into the Go To box.</summary>
    [ObservableProperty]
    private string _goToText = "";

    [ObservableProperty]
    private string _status = "Open a track, or a folder of tracks.";

    public bool HasAudio => Audio is not null;

    public bool HasLoop => Marks is { HasLoop: true };

    public bool HasLoopStart => Marks is { LoopStart: not null };

    public bool HasLoopEnd => Marks is { LoopEnd: not null };

    public bool HasLoopMark => HasLoopStart || HasLoopEnd;

    public bool HasCuts => Marks is { Cuts.Count: > 0 } || CutStart is not null;

    public string PositionText => Audio is { } audio
        ? $"{TimeText.WithFrame(audio.TimeOf(Playhead), Playhead)} of {TimeText.Of(audio.Duration)}"
        : "";

    public string TrimText => Audio is { } audio && Marks is { } marks
        ? $"Trim: {TimeText.WithFrame(audio.TimeOf(marks.TrimStart), marks.TrimStart)} to {TimeText.WithFrame(audio.TimeOf(marks.TrimEnd), marks.TrimEnd)}"
        : "";

    public string CutText => Audio is { } audio && Marks is { } marks
        ? (marks.Cuts.Count == 0 ? "Cuts: none" : $"Cuts: {marks.Cuts.Count}")
          + (CutStart is { } start ? $"; one from {TimeText.WithFrame(audio.TimeOf(start), start)}, no end yet" : "")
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

    partial void OnRepeatChanged(bool value) => _player.Repeat = value;

    partial void OnLoopChanged(bool value) => LoadPlayer(resume: IsPlaying);

    partial void OnPreviewChanged(bool value) => LoadPlayer(resume: IsPlaying);

    /// <summary>The marks as playing hears them: the trim and cuts only with Preview, and a loop only when it is finished and Loop is ticked.</summary>
    private TrackMarks? Heard => Audio is { } audio && Marks is { } marks
        ? new TrackMarks(Preview ? marks.TrimStart : 0, Preview ? marks.TrimEnd : audio.Frames,
                         marks.HasLoop && Loop ? marks.LoopStart : null, marks.HasLoop && Loop ? marks.LoopEnd : null)
        {
            Cuts = Preview ? marks.Cuts : [],
        }
        : null;

    [RelayCommand]
    private async Task OpenFileAsync()
    {
        if (PickFile is null || await PickFile() is not { } path) return;
        ShowTracks([path], Path.GetDirectoryName(Path.GetFullPath(path)) ?? "");
    }

    [RelayCommand]
    private async Task OpenFolderAsync()
    {
        if (PickFolder is null || await PickFolder() is not { } folder) return;

        var tracks = AudioFile.InFolder(folder);
        if (tracks.Count == 0)
        {
            Status = "That folder and the folders in it have no MP3, WAV, or OGG files.";
            return;
        }

        ShowTracks(tracks, folder);
    }

    [RelayCommand(CanExecute = nameof(HasAudio))]
    private void PlayStop()
    {
        if (IsPlaying) Stop();
        else Play();
    }

    private void Play()
    {
        if (Heard is not { } marks) return;
        long from = Playhead >= marks.TrimStart && Playhead < marks.PlayEnd - 1 ? Playhead : marks.TrimStart;
        PlayFrom(from);
    }

    private void Stop()
    {
        _player.Stop();
        IsPlaying = false;
    }

    [RelayCommand(CanExecute = nameof(HasAudio))]
    private void Rewind()
    {
        if (Heard is { } marks) MoveTo(marks.TrimStart);
    }

    [RelayCommand(CanExecute = nameof(HasAudio))]
    private void HearSeam()
    {
        if (Audio is not { } audio || Heard is not { } marks) return;
        long from = marks.ToKept(marks.LoopStart ?? marks.TrimStart);
        PlayFrom(marks.ToSource(Math.Max(from, marks.ToKept(marks.PlayEnd) - audio.FrameOf(SeamLeadIn))));
    }

    [RelayCommand(CanExecute = nameof(HasAudio))]
    private void GoTo()
    {
        if (Audio is not { } audio) return;
        if (!TimeText.TryParseSeconds(GoToText, out double seconds))
        {
            Status = "Type a time as minutes and seconds, like 1:05.250, or as seconds, like 65.25.";
            return;
        }

        if (seconds > audio.Duration.TotalSeconds)
        {
            Status = $"{GoToText.Trim()} is past the end of the track, {TimeText.Of(audio.Duration)}.";
            return;
        }

        MoveTo((long)Math.Round(seconds * audio.SampleRate));
    }

    [RelayCommand(CanExecute = nameof(HasAudio))]
    private async Task CopyTimeAsync()
    {
        if (Audio is not { } audio || CopyText is null) return;
        string time = TimeText.Of(audio.TimeOf(Playhead));
        await CopyText(time);
        Status = $"Copied {time}.";
    }

    [RelayCommand(CanExecute = nameof(HasAudio))]
    private void SetTrimStart() => ChangeMarks(m => m with { TrimStart = Playhead });

    [RelayCommand(CanExecute = nameof(HasAudio))]
    private void SetTrimEnd() => ChangeMarks(m => m with { TrimEnd = Playhead });

    [RelayCommand(CanExecute = nameof(HasAudio))]
    private void ResetTrim() => ChangeMarks(m => m with { TrimStart = 0, TrimEnd = Audio?.Frames ?? m.TrimEnd });

    [RelayCommand(CanExecute = nameof(HasAudio))]
    private void SetCutStart()
    {
        if (Marks is not { } marks) return;
        if (Playhead < marks.TrimStart || Playhead >= marks.TrimEnd)
        {
            Status = "A cut has to sit inside the trim.";
            return;
        }

        CutStart = Playhead;
    }

    [RelayCommand(CanExecute = nameof(HasAudio))]
    private void SetCutEnd()
    {
        if (CutStart is not { } start)
        {
            Status = "Set the cut start first.";
            return;
        }

        if (Playhead <= start)
        {
            Status = "The cut end has to come after the cut start.";
            return;
        }

        var cut = new Cut(start, Playhead);
        if (ChangeMarks(m => m with { Cuts = Merged([.. m.Cuts, cut]) })) CutStart = null;
    }

    [RelayCommand(CanExecute = nameof(HasCuts))]
    private void ClearCuts()
    {
        CutStart = null;
        if (Marks is { Cuts.Count: > 0 }) ChangeMarks(m => m with { Cuts = [] });
    }

    [RelayCommand(CanExecute = nameof(HasAudio))]
    private void SetLoopStart() => ChangeMarks(m => m with { LoopStart = Playhead });

    [RelayCommand(CanExecute = nameof(HasAudio))]
    private void SetLoopEnd() => ChangeMarks(m => m with { LoopEnd = Playhead });

    [RelayCommand(CanExecute = nameof(HasLoopStart))]
    private void ClearLoopStart() => ClearLoopMark(LoopMark.Start);

    [RelayCommand(CanExecute = nameof(HasLoopEnd))]
    private void ClearLoopEnd() => ClearLoopMark(LoopMark.End);

    [RelayCommand(CanExecute = nameof(HasLoopMark))]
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
            await Task.Run(() => OggExport.Write(track.FullPath, audio, marks, to));
            Status = $"Exported {shown}.";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Status = $"{shown} could not be written: {e.Message}";
        }
    }

    /// <summary>Follows the pointer while the waveform is held; playing waits until it is let go.</summary>
    public void Scrub(long frame)
    {
        if (Audio is not { } audio) return;
        if (!_scrubbing)
        {
            _scrubbing = true;
            _resumeAfterScrub = IsPlaying;
            Stop();
        }

        Playhead = Math.Clamp(frame, 0, audio.Frames);
    }

    public void EndScrub()
    {
        if (!_scrubbing) return;
        _scrubbing = false;
        if (_resumeAfterScrub) Resume();
    }

    /// <summary>Moves a loop mark while it is dragged, stopping at the trim, the other mark, and the edges of the cuts beside it; saved when dropped.</summary>
    public void DragLoopMark(LoopMark mark, long frame)
    {
        if (Marks is not { } marks) return;
        bool start = mark == LoopMark.Start;
        if ((start ? marks.LoopStart : marks.LoopEnd) is not { } now) return;

        var (low, high) = start
            ? (Math.Max(marks.TrimStart, CutEndAtOrBefore(marks, now)), Math.Min(CutStartAtOrAfter(marks, now), (marks.LoopEnd ?? marks.TrimEnd) - 1))
            : (Math.Max(CutEndAtOrBefore(marks, now), (marks.LoopStart ?? marks.TrimStart) + 1), Math.Min(marks.TrimEnd, CutStartAtOrAfter(marks, now)));
        if (low > high) return;

        PlaceLine(f => start ? marks with { LoopStart = f } : marks with { LoopEnd = f }, Math.Clamp(frame, low, high), start ? -1 : 1);
    }

    /// <summary>Moves one edge of a cut while it is dragged, stopping at the trim, its other edge, the cuts beside it, and the loop marks; saved when dropped.</summary>
    public void DragCutEdge(int index, bool end, long frame)
    {
        if (Marks is not { } marks || index < 0 || index >= marks.Cuts.Count) return;
        var cut = marks.Cuts[index];
        long[] loop = [.. new[] { marks.LoopStart, marks.LoopEnd }.OfType<long>()];
        var (low, high) = end
            ? (cut.Start + 1, loop.Where(i => i > cut.Start).Append(index + 1 < marks.Cuts.Count ? marks.Cuts[index + 1].Start : marks.TrimEnd).Min())
            : (loop.Where(i => i < cut.End).Append(index > 0 ? marks.Cuts[index - 1].End : marks.TrimStart).Max(), cut.End - 1);
        if (low > high) return;

        TrackMarks At(long f)
        {
            var cuts = marks.Cuts.ToArray();
            cuts[index] = end ? cut with { End = f } : cut with { Start = f };
            return marks with { Cuts = cuts };
        }

        PlaceLine(At, Math.Clamp(frame, low, high), end ? -1 : 1);
    }

    /// <summary>Moves a trim edge while it is dragged, kept between the track's edge and the nearest loop mark or cut; saved when dropped.</summary>
    public void DragTrimEdge(bool end, long frame)
    {
        if (Audio is not { } audio || Marks is not { } marks) return;
        long[] inside = [.. new[] { marks.LoopStart, marks.LoopEnd }.OfType<long>(), .. marks.Cuts.SelectMany(i => new[] { i.Start, i.End })];
        var (low, high) = end
            ? (inside.Append(marks.TrimStart + 1).Max(), audio.Frames)
            : (0L, inside.Append(marks.TrimEnd - 1).Min());
        if (low > high) return;

        PlaceLine(f => end ? marks with { TrimEnd = f } : marks with { TrimStart = f }, Math.Clamp(frame, low, high), end ? 1 : -1);
    }

    public void DropMark()
    {
        if (!_markMoved) return;
        _markMoved = false;
        SaveMarks();
        LoadPlayer(resume: IsPlaying);
    }

    public void ClearLoopMark(LoopMark mark) =>
        ChangeMarks(m => mark == LoopMark.Start ? m with { LoopStart = null } : m with { LoopEnd = null });

    public void RemoveCut(int index) => ChangeMarks(m => m with { Cuts = [.. m.Cuts.Where((_, i) => i != index)] });

    /// <summary>Follows the player; called by the window many times a second.</summary>
    public void Tick()
    {
        if (!IsPlaying) return;
        if (_player.Position is { } position)
        {
            Playhead = position;
            return;
        }

        // It played to the end, so Play starts it over.
        IsPlaying = false;
        if (Heard is { } marks) Playhead = marks.PlayEnd;
    }

    public void Dispose() => _player.Dispose();

    private void ShowTracks(IReadOnlyList<string> paths, string folder)
    {
        Stop();
        Tracks.Clear();
        foreach (string path in paths) Tracks.Add(new TrackItem(path, Path.GetRelativePath(folder, path)));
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

            var marks = MarksFile.Read(track.FullPath, audio.Frames) ?? AudioFile.Marks(track.FullPath, audio.Frames);
            Audio = audio;
            Marks = marks;
            CutStart = null;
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

    /// <summary>Applies, saves, and plays a change to the marks, or says what is wrong with it; true when it was applied.</summary>
    private bool ChangeMarks(Func<TrackMarks, TrackMarks> change)
    {
        if (Audio is not { } audio || Marks is not { } marks) return false;

        var changed = change(marks);
        if (changed.EditProblem(audio.Frames) is { } problem)
        {
            Status = problem;
            return false;
        }

        Marks = changed;
        SaveMarks();
        LoadPlayer(resume: IsPlaying);
        return true;
    }

    // At its limit a line can leave nothing to play, or nothing of the loop; one frame short of it always leaves one.
    private void PlaceLine(Func<long, TrackMarks> at, long frame, int back)
    {
        if (Audio is not { } audio) return;
        var placed = at(frame);
        Moved(placed.EditProblem(audio.Frames) is null ? placed : at(frame + back));
    }

    private static long CutEndAtOrBefore(TrackMarks marks, long frame) =>
        marks.Cuts.Where(i => i.End <= frame).Select(i => i.End).DefaultIfEmpty(marks.TrimStart).Max();

    private static long CutStartAtOrAfter(TrackMarks marks, long frame) =>
        marks.Cuts.Where(i => i.Start >= frame).Select(i => i.Start).DefaultIfEmpty(marks.TrimEnd).Min();

    private void Moved(TrackMarks moved)
    {
        if (Audio is not { } audio || moved.EditProblem(audio.Frames) is not null) return;
        Marks = moved;
        _markMoved = true;
    }

    /// <summary>The cuts in order, any that overlap or touch joined into one.</summary>
    private static Cut[] Merged(IEnumerable<Cut> cuts)
    {
        var merged = new List<Cut>();
        foreach (var cut in cuts.OrderBy(i => i.Start))
        {
            if (merged.Count > 0 && cut.Start <= merged[^1].End) merged[^1] = merged[^1] with { End = Math.Max(merged[^1].End, cut.End) };
            else merged.Add(cut);
        }

        return [.. merged];
    }

    private void SaveMarks()
    {
        if (SelectedTrack is not { } track || Marks is not { } marks) return;
        try
        {
            MarksFile.Write(track.FullPath, marks);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Status = $"The marks could not be saved: {e.Message}";
        }
    }

    private void LoadPlayer(bool resume)
    {
        if (Audio is not { } audio || Heard is not { } marks) return;
        try
        {
            _player.Load(audio, marks);
            if (resume) _player.Play(Playhead);
            else IsPlaying = false;
        }
        catch (Exception e) when (e is InvalidOperationException or DllNotFoundException)
        {
            IsPlaying = false;
            Status = e.Message;
        }
    }

    /// <summary>Moves the play position to <paramref name="frame"/>, and keeps playing from there if it was.</summary>
    private void MoveTo(long frame)
    {
        if (Audio is not { } audio) return;
        Playhead = Math.Clamp(frame, 0, audio.Frames);
        if (IsPlaying) Resume();
    }

    private void Resume()
    {
        if (Heard is { } marks) PlayFrom(Math.Clamp(Playhead, marks.TrimStart, marks.PlayEnd - 1));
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
