using System.Globalization;

namespace OpenSandbox2D.Stats;

/// <summary>Writes stat values for the stats screen. Pure C#.</summary>
public static class StatFormatter
{
    /// <summary>World pixels per metre: a 16 px tile is one metre.</summary>
    public const double PixelsPerMetre = 16.0;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string Format(double value, StatFormat format) => format switch
    {
        StatFormat.Money => "$" + Whole(value),
        StatFormat.SignedMoney => value > 0.5 ? "+$" + Whole(value) : value < -0.5 ? "-$" + Whole(-value) : "$0",
        StatFormat.Distance => Distance(value),
        StatFormat.Duration => Duration(value),
        StatFormat.Stars => value < 0.5 ? "None" : Math.Round(value) == 1 ? "1 star" : $"{Whole(value)} stars",
        StatFormat.Percent => Math.Round(value * 100).ToString("0", Inv) + "%",
        StatFormat.Day => value < 0.5 ? "-" : "Day " + Whole(value),
        _ => Whole(value)
    };

    private static string Whole(double value) => Math.Round(value).ToString("#,0", Inv);

    private static string Distance(double pixels)
    {
        var metres = Math.Max(0, pixels) / PixelsPerMetre;
        return metres >= 1000 ? (metres / 1000).ToString("0.00", Inv) + " km" : Math.Floor(metres).ToString("0", Inv) + " m";
    }

    private static string Duration(double seconds)
    {
        var s = (long)Math.Max(0, seconds);
        var h = s / 3600;
        var m = s / 60 % 60;
        if (h > 0)
            return $"{h}h {m:00}m";
        return m > 0 ? $"{m}m {s % 60:00}s" : $"{s}s";
    }
}
