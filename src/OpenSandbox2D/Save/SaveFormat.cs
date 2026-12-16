using System.Globalization;

namespace OpenSandbox2D.Save;

/// <summary>Short strings for slot cards and the pause card. Pure C#.</summary>
public static class SaveFormat
{
    public static string PlayTime(double seconds)
    {
        var total = (int)Math.Max(0, seconds) / 60;
        var h = total / 60;
        var m = total % 60;
        return h > 0 ? $"{h}h {m:00}m" : $"{m}m";
    }

    /// <summary>"14:30" with minutes rounded down to tens, like the HUD clock.</summary>
    public static string Clock(float hour)
    {
        var h = (int)MathF.Floor(hour) % 24;
        var m = (int)((hour - MathF.Floor(hour)) * 60f) / 10 * 10;
        return $"{h:00}:{m:00}";
    }

    public static string DayAndTime(int day, float hour) => $"Day {day}, {Clock(hour)}";

    public static string SavedAt(DateTime utc, DateTime nowUtc)
    {
        var local = utc.ToLocalTime();
        var now = nowUtc.ToLocalTime();
        var time = local.ToString("HH:mm", CultureInfo.InvariantCulture);
        if (local.Date == now.Date)
            return $"Today {time}";
        if (local.Date == now.Date.AddDays(-1))
            return $"Yesterday {time}";
        return local.ToString("d MMM yyyy", CultureInfo.InvariantCulture) + " " + time;
    }
}
