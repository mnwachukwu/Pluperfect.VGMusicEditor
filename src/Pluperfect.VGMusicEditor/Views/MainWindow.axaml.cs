using System.Diagnostics.CodeAnalysis;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Pluperfect.VGMusicEditor.Audio;
using Pluperfect.VGMusicEditor.ViewModels;

namespace Pluperfect.VGMusicEditor.Views;

[SuppressMessage("Design", "CA1001", Justification = "The view model is disposed when the window closes.")]
public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _vm = new();
    private readonly DispatcherTimer _timer;
    private bool _showingView;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _vm;

        _vm.PickFile = PickFileAsync;
        _vm.PickFolder = PickFolderAsync;
        _vm.Confirm = question => new ConfirmWindow(question).ShowDialog<bool>(this);
        _vm.CopyText = text => Clipboard?.SetTextAsync(text) ?? Task.CompletedTask;

        Waveform.SeekRequested = _vm.Scrub;
        Waveform.SeekEnded = _vm.EndScrub;
        Waveform.LoopMarkDragged = _vm.DragLoopMark;
        Waveform.CutEdgeDragged = _vm.DragCutEdge;
        Waveform.TrimEdgeDragged = _vm.DragTrimEdge;
        Waveform.MarkDropped = _vm.DropMark;
        Waveform.LoopMarkCleared = _vm.ClearLoopMark;
        Waveform.CutRemoved = _vm.RemoveCut;
        Waveform.ViewChanged = ShowWaveformView;
        Waveform.FollowChanged = following =>
        {
            RecenterButton.IsVisible = !following;
            ScrollMarks.ShowsPlayhead = !following;
        };
        ScrollMarks.Bar = WaveformScroll;
        RecenterButton.Click += (_, _) => Waveform.Recenter();
        WaveformScroll.ValueChanged += (_, e) =>
        {
            if (!_showingView) Waveform.ScrollTo(e.NewValue);
        };
        ZoomInButton.Click += (_, _) => Waveform.ZoomIn();
        ZoomOutButton.Click += (_, _) => Waveform.ZoomOut();
        ZoomFitButton.Click += (_, _) => Waveform.ZoomToFit();

        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(33), DispatcherPriority.Background, (_, _) => _vm.Tick());
        _timer.Start();

        Closed += (_, _) =>
        {
            _timer.Stop();
            _vm.Dispose();
        };
    }

    // Setting the bar raises its ValueChanged, which must not scroll the waveform back.
    private void ShowWaveformView()
    {
        _showingView = true;
        double visible = Waveform.ViewFrames;
        WaveformScroll.Maximum = Math.Max(0, (Waveform.Audio?.Frames ?? 0) - visible);
        WaveformScroll.ViewportSize = visible;
        WaveformScroll.SmallChange = visible / 10;
        WaveformScroll.LargeChange = visible * 0.9;
        WaveformScroll.Value = Waveform.ViewStart;
        _showingView = false;
        ScrollMarks.InvalidateVisual();
    }

    private async Task<string?> PickFileAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open Track",
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("MP3, WAV, or OGG") { Patterns = [.. AudioFile.Extensions.Select(x => $"*{x}")] }],
        });
        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    private async Task<string?> PickFolderAsync()
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Open Folder",
            AllowMultiple = false,
        });
        return folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
    }
}
