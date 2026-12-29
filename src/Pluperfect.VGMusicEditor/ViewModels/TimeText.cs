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

    /// <summary>Whole milliseconds as minutes and seconds with <paramref name="decimals"/> places: 1:05, 1:05.2.</summary>
    public static string OfMilliseconds(long milliseconds, int decimals)
    {
        string text = string.Create(CultureInfo.InvariantCulture, $"{milliseconds / 60000}:{milliseconds / 1000 % 60:00}");
        return decimals == 0 ? text : text + "." + (milliseconds % 1000).ToString("000", CultureInfo.InvariantCulture)[..decimals];
    }

    /// <summary>Reads a typed time: [hours:]minutes:seconds, or seconds alone, the seconds with any decimals.</summary>
    public static bool TryParseSeconds(string? text, out double seconds)
    {
        seconds = 0;
        string[] parts = (text ?? "").Trim().Split(':');
        if (parts.Length > 3) return false;

        for (int i = 0; i < parts.Length; i++)
        {
            var style = i == parts.Length - 1 ? NumberStyles.AllowDecimalPoint : NumberStyles.None;
            if (!double.TryParse(parts[i], style, CultureInfo.InvariantCulture, out double value) || (i > 0 && value >= 60)) return false;
            seconds = seconds * 60 + value;
        }

        return true;
    }
}
