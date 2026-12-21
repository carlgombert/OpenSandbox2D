namespace OpenSandbox2D.Seasons;

/// <summary>A calendar date. <see cref="Year"/> and <see cref="DayOfSeason"/> are 1-based.</summary>
public readonly record struct CalendarDate(int Year, Season Season, int DayOfSeason)
{
    /// <summary>"Fall 12" for the HUD.</summary>
    public string Short => $"{SeasonNames.Display(Season)} {DayOfSeason}";

    /// <summary>"Fall 12, Year 2" for logs and the console.</summary>
    public string Long => $"{SeasonNames.Display(Season)} {DayOfSeason}, Year {Year}";
}

/// <summary>Sunrise and sunset in hours (0..24) for one day.</summary>
public readonly record struct SunTimes(float Sunrise, float Sunset)
{
    public float DayLength => Sunset - Sunrise;
    public float Noon => (Sunrise + Sunset) * 0.5f;
    public bool IsDaylight(float hour) => hour >= Sunrise && hour < Sunset;
}
