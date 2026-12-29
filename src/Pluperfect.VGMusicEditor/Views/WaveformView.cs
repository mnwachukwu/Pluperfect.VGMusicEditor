using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Pluperfect.VGMusicEditor.Audio;
using Pluperfect.VGMusicEditor.ViewModels;

namespace Pluperfect.VGMusicEditor.Views;

/// <summary>
/// A track's waveform under a time line, with its trim, loop, and play position. The wheel zooms around the pointer,
/// Shift and the wheel or a right-button drag scroll, and holding the left button moves the play position, or the
/// loop mark it was pressed on. Double-clicking a loop mark clears it.
/// </summary>
public sealed class WaveformView : Control
{
    /// <summary>The closest zoom: one frame every 16 pixels.</summary>
    private const double MinFramesPerPixel = 1.0 / 16;
    private const double ZoomStep = 1.25;
    private const double RulerHeight = 20;
    private const double MinLabelSpacing = 80;

    /// <summary>Spacings for the time line's labels in milliseconds, each with how many ticks divide it.</summary>
    private static readonly (long Milliseconds, int Ticks)[] RulerSteps =
    [
        (1, 5), (2, 4), (5, 5), (10, 5), (20, 4), (50, 5), (100, 5), (200, 4), (500, 5), (1_000, 5), (2_000, 4),
        (5_000, 5), (10_000, 5), (15_000, 3), (30_000, 6), (60_000, 6), (120_000, 4), (300_000, 5), (600_000, 5),
    ];

    public static readonly StyledProperty<PcmAudio?> AudioProperty =
        AvaloniaProperty.Register<WaveformView, PcmAudio?>(nameof(Audio));

    public static readonly StyledProperty<TrackMarks?> MarksProperty =
        AvaloniaProperty.Register<WaveformView, TrackMarks?>(nameof(Marks));

    public static readonly StyledProperty<long> PlayheadProperty =
        AvaloniaProperty.Register<WaveformView, long>(nameof(Playhead));

    public static readonly StyledProperty<bool> FollowPlayheadProperty =
        AvaloniaProperty.Register<WaveformView, bool>(nameof(FollowPlayhead));

    private static readonly ImmutableSolidColorBrush BackgroundBrush = new(Color.Parse("#1B1D22"));
    private static readonly ImmutableSolidColorBrush TrimmedOut = new(Color.Parse("#B0000000"));
    private static readonly ImmutableSolidColorBrush LoopTint = new(Color.Parse("#2869F0AE"));
    private static readonly ImmutablePen WavePen = new(Color.Parse("#4FC3F7").ToUInt32());
    private static readonly ImmutablePen CenterPen = new(Color.Parse("#33FFFFFF").ToUInt32());
    private static readonly ImmutablePen TrimPen = new(Color.Parse("#FF5252").ToUInt32(), 2);
    private static readonly ImmutablePen LoopPen = new(Color.Parse("#69F0AE").ToUInt32(), 2);
    private static readonly ImmutablePen PlayheadPen = new(Colors.White.ToUInt32(), 1.5);
    private static readonly ImmutableSolidColorBrush RulerBrush = new(Color.Parse("#25282F"));
    private static readonly ImmutableSolidColorBrush RulerTextBrush = new(Color.Parse("#B0FFFFFF"));
    private static readonly ImmutablePen TickPen = new(Color.Parse("#80FFFFFF").ToUInt32());
    private static readonly Cursor GrabCursor = new(StandardCursorType.SizeWestEast);

    /// <summary>How near a loop mark, in pixels, a press grabs it.</summary>
    private const double GrabDistance = 5;

    private double _start;
    private double _framesPerPixel;
    private bool _fitted = true;
    private Point? _panFrom;
    private bool _seeking;
    private LoopMark? _draggedMark;
    private (PcmAudio Audio, double Start, double Scale, int Columns)? _peaksKey;
    private (float Min, float Max)[] _peaks = [];

    static WaveformView()
    {
        AffectsRender<WaveformView>(AudioProperty, MarksProperty, PlayheadProperty);
    }

    public WaveformView()
    {
        ClipToBounds = true;
        Focusable = true;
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

    /// <summary>Whether the view scrolls to keep the play position on screen.</summary>
    public bool FollowPlayhead
    {
        get => GetValue(FollowPlayheadProperty);
        set => SetValue(FollowPlayheadProperty, value);
    }

    /// <summary>Called with the frame under the pointer while the left button is held.</summary>
    public Action<long>? SeekRequested { get; set; }

    /// <summary>Called when the left button is let go.</summary>
    public Action? SeekEnded { get; set; }

    /// <summary>Called with the frame under the pointer while a loop mark is dragged.</summary>
    public Action<LoopMark, long>? LoopMarkDragged { get; set; }

    /// <summary>Called when a dragged loop mark is let go.</summary>
    public Action? LoopMarkDropped { get; set; }

    /// <summary>Called when a loop mark is double-clicked.</summary>
    public Action<LoopMark>? LoopMarkCleared { get; set; }

    public void ZoomIn() => ZoomAround(Bounds.Width / 2, ZoomStep * ZoomStep);

    public void ZoomOut() => ZoomAround(Bounds.Width / 2, 1 / (ZoomStep * ZoomStep));

    /// <summary>Shows the whole track.</summary>
    public void ZoomToFit()
    {
        _fitted = true;
        Fit();
        InvalidateVisual();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == AudioProperty) ZoomToFit();
        else if (change.Property == PlayheadProperty) KeepPlayheadInView();
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        if (_fitted) Fit();
        else ClampView();
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (Audio is null) return;

        double sideways = e.Delta.X != 0 ? -e.Delta.X : e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -e.Delta.Y : 0;
        if (sideways != 0) ScrollBy(sideways * Bounds.Width / 8);
        else if (e.Delta.Y != 0) ZoomAround(e.GetPosition(this).X, Math.Pow(ZoomStep, e.Delta.Y));
        e.Handled = true;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (Audio is null) return;

        var point = e.GetCurrentPoint(this);
        if (point.Properties.IsLeftButtonPressed && LoopMarkAt(point.Position.X) is { } mark)
        {
            if (e.ClickCount == 2)
            {
                LoopMarkCleared?.Invoke(mark);
            }
            else
            {
                _draggedMark = mark;
                e.Pointer.Capture(this);
            }
        }
        else if (point.Properties.IsLeftButtonPressed)
        {
            _seeking = true;
            e.Pointer.Capture(this);
            SeekRequested?.Invoke(FrameAt(point.Position.X));
        }
        else if (point.Properties.IsRightButtonPressed || point.Properties.IsMiddleButtonPressed)
        {
            _panFrom = point.Position;
            e.Pointer.Capture(this);
        }

        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var at = e.GetPosition(this);

        if (_draggedMark is { } mark)
        {
            LoopMarkDragged?.Invoke(mark, FrameAt(at.X));
        }
        else if (_seeking)
        {
            SeekRequested?.Invoke(FrameAt(at.X));
        }
        else if (_panFrom is { } from)
        {
            ScrollBy(from.X - at.X);
            _panFrom = at;
        }
        else
        {
            Cursor = LoopMarkAt(at.X) is not null ? GrabCursor : null;
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (!_seeking && _panFrom is null && _draggedMark is null) return;
        e.Pointer.Capture(null);
        EndDrag();
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        EndDrag();
    }

    private void EndDrag()
    {
        _panFrom = null;
        if (_draggedMark is not null)
        {
            _draggedMark = null;
            LoopMarkDropped?.Invoke();
        }

        if (!_seeking) return;
        _seeking = false;
        SeekEnded?.Invoke();
    }

    /// <summary>The loop mark within <see cref="GrabDistance"/> of <paramref name="x"/>, the nearer if both are.</summary>
    private LoopMark? LoopMarkAt(double x)
    {
        double Distance(long? frame) => frame is { } f ? Math.Abs(XOf(f) - x) : double.MaxValue;
        double start = Distance(Marks?.LoopStart), end = Distance(Marks?.LoopEnd);
        if (Math.Min(start, end) > GrabDistance) return null;
        return start <= end ? LoopMark.Start : LoopMark.End;
    }

    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var size = Bounds.Size;
        context.FillRectangle(BackgroundBrush, new Rect(size));
        if (Audio is not { } audio || size.Width < 1) return;
        if (_framesPerPixel <= 0) Fit();

        double waveHeight = Math.Max(0, size.Height - RulerHeight);
        double middle = RulerHeight + waveHeight / 2;
        double half = Math.Max(1, waveHeight / 2 - 4);

        DrawRuler(context, audio, size.Width);

        if (Marks is { HasLoop: true, LoopStart: { } loopStart, LoopEnd: { } loopEnd })
            context.FillRectangle(LoopTint, Span(loopStart, loopEnd, size.Height));

        context.DrawLine(CenterPen, new Point(0, middle), new Point(size.Width, middle));
        if (_framesPerPixel >= 1) DrawPeaks(context, audio, (int)Math.Ceiling(size.Width), middle, half);
        else DrawSamples(context, audio, size.Width, middle, half);

        if (Marks is { } marks)
        {
            context.FillRectangle(TrimmedOut, Span(0, marks.TrimStart, size.Height));
            context.FillRectangle(TrimmedOut, Span(marks.TrimEnd, audio.Frames, size.Height));
            DrawMark(context, TrimPen, marks.TrimStart, size.Height);
            DrawMark(context, TrimPen, marks.TrimEnd, size.Height);
            if (marks.LoopStart is { } start) DrawMark(context, LoopPen, start, size.Height);
            if (marks.LoopEnd is { } end) DrawMark(context, LoopPen, end, size.Height);
        }

        DrawMark(context, PlayheadPen, Playhead, size.Height);
    }

    /// <summary>Labels times at the closest spacing that leaves room for them, with smaller ticks between.</summary>
    private void DrawRuler(DrawingContext context, PcmAudio audio, double width)
    {
        context.FillRectangle(RulerBrush, new Rect(0, 0, width, RulerHeight));
        context.DrawLine(CenterPen, new Point(0, RulerHeight - 0.5), new Point(width, RulerHeight - 0.5));

        double pixelsPerMs = audio.SampleRate / 1000.0 / _framesPerPixel;
        var (step, ticks) = RulerSteps.FirstOrDefault(s => s.Milliseconds * pixelsPerMs >= MinLabelSpacing, RulerSteps[^1]);
        int decimals = step >= 1_000 ? 0 : step >= 100 ? 1 : step >= 10 ? 2 : 3;

        double firstMs = _start / audio.SampleRate * 1000;
        long first = Math.Max(0, (long)Math.Floor(firstMs * ticks / step));
        long last = (long)Math.Ceiling((firstMs + width / pixelsPerMs) * ticks / step);

        for (long i = first; i <= last; i++)
        {
            double x = Math.Round((i * (double)step / ticks - firstMs) * pixelsPerMs) + 0.5;
            bool labeled = i % ticks == 0;
            context.DrawLine(TickPen, new Point(x, labeled ? 0 : RulerHeight - 5), new Point(x, RulerHeight));
            if (!labeled) continue;

            var label = new FormattedText(TimeText.OfMilliseconds(i / ticks * step, decimals), CultureInfo.InvariantCulture,
                                          FlowDirection.LeftToRight, Typeface.Default, 11, RulerTextBrush);
            context.DrawText(label, new Point(x + 3, (RulerHeight - label.Height) / 2));
        }
    }

    private void DrawPeaks(DrawingContext context, PcmAudio audio, int columns, double middle, double half)
    {
        var key = (audio, _start, _framesPerPixel, columns);
        if (_peaksKey != key)
        {
            _peaks = WaveformPeaks.Of(audio, _start, _framesPerPixel, columns);
            _peaksKey = key;
        }

        for (int x = 0; x < _peaks.Length; x++)
        {
            var (min, max) = _peaks[x];
            if (min == 0 && max == 0) continue;
            double top = middle - max * half;
            double bottom = middle - min * half;
            context.DrawLine(WavePen, new Point(x + 0.5, top), new Point(x + 0.5, Math.Max(bottom, top + 1)));
        }
    }

    // Zoomed in past one frame a pixel: a line through each frame, its channels averaged.
    private void DrawSamples(DrawingContext context, PcmAudio audio, double width, double middle, double half)
    {
        long first = Math.Max(0, (long)Math.Floor(_start));
        long last = Math.Min(audio.Frames - 1, (long)Math.Ceiling(_start + width * _framesPerPixel));
        Point? previous = null;

        for (long frame = first; frame <= last; frame++)
        {
            float sum = 0;
            for (int c = 0; c < audio.Channels; c++) sum += audio.Samples[frame * audio.Channels + c];

            var point = new Point(XOf(frame), middle - sum / audio.Channels * half);
            if (previous is { } p) context.DrawLine(WavePen, p, point);
            context.FillRectangle(WavePen.Brush!, new Rect(point.X - 1.5, point.Y - 1.5, 3, 3));
            previous = point;
        }
    }

    private void DrawMark(DrawingContext context, IPen pen, long frame, double height)
    {
        double x = XOf(frame);
        if (x < -2 || x > Bounds.Width + 2) return;
        context.DrawLine(pen, new Point(x, 0), new Point(x, height));
    }

    private Rect Span(long from, long to, double height)
    {
        double left = Math.Clamp(XOf(from), 0, Bounds.Width);
        double right = Math.Clamp(XOf(to), 0, Bounds.Width);
        return new Rect(left, 0, Math.Max(0, right - left), height);
    }

    private double XOf(long frame) => (frame - _start) / _framesPerPixel;

    private long FrameAt(double x) =>
        Math.Clamp((long)Math.Round(_start + x * _framesPerPixel), 0, Audio?.Frames ?? 0);

    private double MaxFramesPerPixel => Audio is { } audio && Bounds.Width > 0
        ? Math.Max(MinFramesPerPixel, audio.Frames / Bounds.Width)
        : 1;

    private void Fit()
    {
        _start = 0;
        _framesPerPixel = MaxFramesPerPixel;
    }

    private void ZoomAround(double x, double factor)
    {
        if (Audio is null || Bounds.Width <= 0) return;
        double anchor = _start + x * _framesPerPixel;
        _framesPerPixel = Math.Clamp(_framesPerPixel / factor, MinFramesPerPixel, MaxFramesPerPixel);
        _start = anchor - x * _framesPerPixel;
        _fitted = _framesPerPixel >= MaxFramesPerPixel;
        ClampView();
        InvalidateVisual();
    }

    private void ScrollBy(double pixels)
    {
        _start += pixels * _framesPerPixel;
        ClampView();
        InvalidateVisual();
    }

    private void ClampView()
    {
        if (Audio is not { } audio) return;
        _framesPerPixel = Math.Clamp(_framesPerPixel, MinFramesPerPixel, MaxFramesPerPixel);
        _start = Math.Clamp(_start, 0, Math.Max(0, audio.Frames - Bounds.Width * _framesPerPixel));
    }

    private void KeepPlayheadInView()
    {
        if (!FollowPlayhead || Audio is null) return;
        double visible = Bounds.Width * _framesPerPixel;
        if (Playhead >= _start && Playhead < _start + visible) return;

        _start = Playhead - visible * 0.05;
        ClampView();
    }
}
