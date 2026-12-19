using System.Globalization;

namespace Drift;

public static class TimeText
{
    public const int MinMinutes = 1;
    public const int MaxMinutes = 24 * 60;

    /// <summary>Parses the custom minutes box: a whole number from 1 to 1440.</summary>
    public static bool TryParseMinutes(string? text, out int minutes)
    {
        if (int.TryParse(text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out minutes)
            && minutes is >= MinMinutes and <= MaxMinutes)
        {
            return true;
        }

        minutes = 0;
        return false;
    }

    /// <summary>Clock-style remaining time for the window: "4:05" or "1:02:03".</summary>
    public static string Clock(TimeSpan remaining)
    {
        var seconds = (long)Math.Ceiling(Math.Max(0, remaining.TotalSeconds));
        var h = seconds / 3600;
        var m = seconds / 60 % 60;
        var s = seconds % 60;
        return h > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{h}:{m:00}:{s:00}")
            : string.Create(CultureInfo.InvariantCulture, $"{m}:{s:00}");
    }

    /// <summary>Short tray tooltip text: "Sleep in 23 min", "Shut down in 45 s".</summary>
    public static string Tooltip(PowerAction action, TimeSpan remaining)
    {
        var seconds = (long)Math.Ceiling(Math.Max(0, remaining.TotalSeconds));
        var amount = seconds >= 60
            ? string.Create(CultureInfo.InvariantCulture, $"{(seconds + 59) / 60} min")
            : string.Create(CultureInfo.InvariantCulture, $"{seconds} s");
        return $"{action.Label()} in {amount}";
    }
}
