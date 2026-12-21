namespace OpenSandbox2D.Seasons;

/// <summary>
/// Read-only view of the calendar for other systems (weather, music, shops, fishing). The host owns the calendar;
/// LAN guests see the host's date. Implemented by <see cref="GameCalendar"/>.
/// </summary>
public interface ISeasonSource
{
    Season CurrentSeason { get; }
    /// <summary>1-based day within the current season.</summary>
    int DayOfSeason { get; }
    int DaysPerSeason { get; }
    /// <summary>0 at the first midnight of the season, approaching 1 at its last midnight (includes the hour).</summary>
    float SeasonProgress { get; }
    /// <summary>Weather odds for the current season, from <c>content/data/seasons.json</c>.</summary>
    ClimateOdds Climate { get; }
}

/// <summary>
/// Per-day weather odds for a season (fractions 0..1, not required to sum to 1) and a typical temperature range.
/// The calendar only reports them; a weather system decides what to do with them.
/// </summary>
public readonly record struct ClimateOdds(
    float Clear,
    float Rain,
    float Storm,
    float Snow,
    float Fog,
    float TempLowC,
    float TempHighC)
{
    public static ClimateOdds Mild => new(0.6f, 0.25f, 0.05f, 0f, 0.1f, 10f, 20f);
}
