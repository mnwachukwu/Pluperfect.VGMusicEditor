using System.Globalization;

namespace Pluperfect.VGMusicEditor.ViewModels;

internal static class TimeText
{
    /// <summary>Minutes, seconds, and milliseconds: 1:05.250.</summary>
    public static string Of(TimeSpan time) =>
        string.Create(CultureInfo.InvariantCulture, $"{(int)time.TotalMinutes}:{time.Seconds:00}.{time.Milliseconds:000}");

    /// <summary>A time with its frame number, which is what the tags hold.</summary>
    public static string WithFrame(TimeSpan time, long frame) =>
        string.Create(CultureInfo.CurrentCulture, $"{Of(time)} (frame {frame:N0})");
}
