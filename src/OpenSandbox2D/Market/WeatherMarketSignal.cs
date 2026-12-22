using OpenSandbox2D.Seasons;
using OpenSandbox2D.Weather;

namespace OpenSandbox2D.Market;

/// <summary>
/// Turns the start of a weather spell into a <c>"weather"</c> market event subject (see content/data/market/events.json).
/// Pure, so the mapping is tested. Ordinary weather for the season returns null.
/// </summary>
public static class WeatherMarketSignal
{
    public static string? SubjectFor(WeatherKind kind, Season season) => kind switch
    {
        WeatherKind.HeavyRain => "heavy_rain",
        WeatherKind.Thunderstorm => "storm",
        WeatherKind.Snow when season == Season.Fall || season == Season.Spring => "frost",
        WeatherKind.Snow when season == Season.Summer => "cold_snap",
        _ => null
    };

    public static MarketSeason ToMarketSeason(Season season) => season switch
    {
        Season.Spring => MarketSeason.Spring,
        Season.Summer => MarketSeason.Summer,
        Season.Fall => MarketSeason.Autumn,
        _ => MarketSeason.Winter
    };
}
