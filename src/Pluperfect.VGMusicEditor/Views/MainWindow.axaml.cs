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
        Waveform.LoopMarkDropped = _vm.DropLoopMark;
        Waveform.LoopMarkCleared = _vm.ClearLoopMark;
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
