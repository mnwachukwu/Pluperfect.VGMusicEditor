using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.VisualTree;
using Pluperfect.VGMusicEditor.Audio;

namespace Pluperfect.VGMusicEditor.Views;

/// <summary>The trim, cuts, loop, and play position drawn over the waveform's scroll bar.</summary>
public sealed class ScrollBarMarks : Control
{
    public static readonly StyledProperty<PcmAudio?> AudioProperty =
        AvaloniaProperty.Register<ScrollBarMarks, PcmAudio?>(nameof(Audio));

    public static readonly StyledProperty<TrackMarks?> MarksProperty =
        AvaloniaProperty.Register<ScrollBarMarks, TrackMarks?>(nameof(Marks));

    public static readonly StyledProperty<long> PlayheadProperty =
        AvaloniaProperty.Register<ScrollBarMarks, long>(nameof(Playhead));

    public static readonly StyledProperty<long?> PendingCutProperty =
        AvaloniaProperty.Register<ScrollBarMarks, long?>(nameof(PendingCut));

    public static readonly StyledProperty<bool> ShowsPlayheadProperty =
        AvaloniaProperty.Register<ScrollBarMarks, bool>(nameof(ShowsPlayhead));

    static ScrollBarMarks()
    {
        AffectsRender<ScrollBarMarks>(AudioProperty, MarksProperty, PlayheadProperty, PendingCutProperty,
                                      ShowsPlayheadProperty);
    }

    public PcmAudio? Audio
    {
        get => GetValue(AudioProperty);
        set => SetValue(AudioProperty, value);
    }

    public TrackMarks? Marks
    {
        get => GetValue(MarksProperty);
        set => SetValue(MarksProperty, value);
    }

    public long Playhead
    {
        get => GetValue(PlayheadProperty);
        set => SetValue(PlayheadProperty, value);
    }

    public long? PendingCut
    {
        get => GetValue(PendingCutProperty);
        set => SetValue(PendingCutProperty, value);
    }

    /// <summary>Whether the play position is marked: only while the view is not following it.</summary>
    public bool ShowsPlayhead
    {
        get => GetValue(ShowsPlayheadProperty);
        set => SetValue(ShowsPlayheadProperty, value);
    }

    /// <summary>The bar the marks are drawn over.</summary>
    public ScrollBar? Bar { get; set; }

    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (Audio is not { Frames: > 0 } audio || Bar is not { } bar) return;

        var track = bar.GetVisualDescendants().OfType<Track>().FirstOrDefault();
        var thumb = track?.GetVisualDescendants().OfType<Thumb>().FirstOrDefault();
        if (track is null || thumb is null || track.TranslatePoint(default, this) is not { } origin) return;

        var area = new Rect(origin, track.Bounds.Size);
        double thumbWidth = thumb.Bounds.Width;
        double travel = Math.Max(0, area.Width - thumbWidth);
        double viewport = bar.ViewportSize;
        double range = bar.Maximum;

        // Where the thumb's center sits with the frame centered in view. The track keeps the thumb a minimum width,
        // so zoomed far in this is not the frame's share of the track.
        double XOf(long frame) => range > 0
            ? area.X + thumbWidth / 2 + travel * (frame - viewport / 2) / range
            : area.X + area.Width * frame / audio.Frames;

        void Tick(IPen pen, long frame)
        {
            double x = XOf(frame);
            context.DrawLine(pen, new Point(x, area.Top), new Point(x, area.Bottom));
        }

        if (Marks is { } marks)
        {
            foreach (var cut in marks.Cuts)
            {
                double left = XOf(cut.Start);
                context.FillRectangle(WaveformView.TrimmedOut,
                                      new Rect(left, area.Top, Math.Max(0, XOf(cut.End) - left), area.Height));
            }

            if (marks.TrimStart > 0) Tick(WaveformView.TrimPen, marks.TrimStart);
            if (marks.TrimEnd < audio.Frames) Tick(WaveformView.TrimPen, marks.TrimEnd);
            foreach (var cut in marks.Cuts)
            {
                Tick(WaveformView.CutPen, cut.Start);
                Tick(WaveformView.CutPen, cut.End);
            }

            if (marks.LoopStart is { } start) Tick(WaveformView.LoopPen, start);
            if (marks.LoopEnd is { } end) Tick(WaveformView.LoopPen, end);
        }

        if (PendingCut is { } pending) Tick(WaveformView.CutPen, pending);
        if (ShowsPlayhead) Tick(WaveformView.PlayheadPen, Playhead);
    }
}
