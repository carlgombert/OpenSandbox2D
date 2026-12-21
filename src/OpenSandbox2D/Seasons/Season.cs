namespace OpenSandbox2D.Seasons;

/// <summary>The four seasons, in calendar order. Ids and on-screen names use "Fall", never "Autumn".</summary>
public enum Season
{
    Spring = 0,
    Summer = 1,
    Fall = 2,
    Winter = 3
}

public static class SeasonNames
{
    public static readonly Season[] All = { Season.Spring, Season.Summer, Season.Fall, Season.Winter };

    /// <summary>"Spring", "Summer", "Fall", "Winter": for the HUD and for music track names (Fall1.mp3).</summary>
    public static string Display(Season s) => s switch
    {
        Season.Spring => "Spring",
        Season.Summer => "Summer",
        Season.Fall => "Fall",
        _ => "Winter"
    };

    /// <summary>Lower-case id used in JSON ("spring", "summer", "fall", "winter").</summary>
    public static string Id(Season s) => Display(s).ToLowerInvariant();

    /// <summary>Parses an id or display name; "autumn" is accepted as an alias for <see cref="Season.Fall"/>.</summary>
    public static bool TryParse(string? text, out Season season)
    {
        switch (text?.Trim().ToLowerInvariant())
        {
            case "spring":
                season = Season.Spring;
                return true;
            case "summer":
                season = Season.Summer;
                return true;
            case "fall":
            case "autumn":
                season = Season.Fall;
                return true;
            case "winter":
                season = Season.Winter;
                return true;
            default:
                season = Season.Spring;
                return false;
        }
    }

    public static Season Next(Season s) => (Season)(((int)s + 1) % 4);
}
