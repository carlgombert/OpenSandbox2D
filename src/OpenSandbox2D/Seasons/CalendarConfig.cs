using System.Text.Json;

namespace OpenSandbox2D.Seasons;

/// <summary>Calendar and climate settings from <c>content/data/seasons.json</c>. Pure.</summary>
public sealed class CalendarConfig
{
    /// <summary>Length of every season in game days.</summary>
    public int DaysPerSeason { get; init; } = 10;
    /// <summary>Clock day 1 of a new game falls on this season and day.</summary>
    public Season StartSeason { get; init; } = Season.Summer;
    public int StartDayOfSeason { get; init; } = 1;

    /// <summary>Earliest sunrise (midsummer) and latest sunrise (midwinter), in hours.</summary>
    public float SunriseEarliest { get; init; } = 5.2f;
    public float SunriseLatest { get; init; } = 7.8f;
    /// <summary>Latest sunset (midsummer) and earliest sunset (midwinter), in hours.</summary>
    public float SunsetLatest { get; init; } = 21f;
    public float SunsetEarliest { get; init; } = 16.6f;
    /// <summary>Where in the year (0 = first day of spring, 1 = end of winter) the longest day falls.</summary>
    public float LongestDay { get; init; } = 0.31f;

    /// <summary>Sunrise and sunset the lighting keyframes in lighting.json were authored for.</summary>
    public float BaseSunrise { get; init; } = 6f;
    public float BaseSunset { get; init; } = 19.5f;

    public IReadOnlyDictionary<Season, ClimateOdds> Climate { get; init; } = DefaultClimate();

    public ClimateOdds ClimateFor(Season s) => Climate.TryGetValue(s, out var c) ? c : ClimateOdds.Mild;

    public static Dictionary<Season, ClimateOdds> DefaultClimate() => new()
    {
        [Season.Spring] = new(0.5f, 0.35f, 0.05f, 0.02f, 0.08f, 5f, 17f),
        [Season.Summer] = new(0.7f, 0.15f, 0.12f, 0f, 0.03f, 16f, 29f),
        [Season.Fall] = new(0.45f, 0.35f, 0.04f, 0.03f, 0.15f, 4f, 16f),
        [Season.Winter] = new(0.35f, 0.05f, 0.02f, 0.45f, 0.13f, -8f, 2f)
    };

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static CalendarConfig LoadFromFile(string path) =>
        File.Exists(path) ? Parse(File.ReadAllText(path)) : new CalendarConfig();

    public static CalendarConfig Parse(string json)
    {
        var dto = JsonSerializer.Deserialize<FileDto>(json, Json) ?? new FileDto();
        var c = dto.Calendar ?? new CalendarDto();
        var d = new CalendarConfig();
        var climate = DefaultClimate();
        if (dto.Climate is not null)
        {
            foreach (var (key, odds) in dto.Climate)
            {
                if (!SeasonNames.TryParse(key, out var s) || odds is null)
                    continue;
                var fallback = climate[s];
                climate[s] = new ClimateOdds(
                    odds.Clear ?? fallback.Clear,
                    odds.Rain ?? fallback.Rain,
                    odds.Storm ?? fallback.Storm,
                    odds.Snow ?? fallback.Snow,
                    odds.Fog ?? fallback.Fog,
                    odds.TempLowC ?? fallback.TempLowC,
                    odds.TempHighC ?? fallback.TempHighC);
            }
        }

        return new CalendarConfig
        {
            DaysPerSeason = Math.Max(1, c.DaysPerSeason ?? d.DaysPerSeason),
            StartSeason = SeasonNames.TryParse(c.StartSeason, out var start) ? start : d.StartSeason,
            StartDayOfSeason = Math.Max(1, c.StartDay ?? d.StartDayOfSeason),
            SunriseEarliest = dto.Sun?.SunriseEarliest ?? d.SunriseEarliest,
            SunriseLatest = dto.Sun?.SunriseLatest ?? d.SunriseLatest,
            SunsetLatest = dto.Sun?.SunsetLatest ?? d.SunsetLatest,
            SunsetEarliest = dto.Sun?.SunsetEarliest ?? d.SunsetEarliest,
            LongestDay = dto.Sun?.LongestDay ?? d.LongestDay,
            BaseSunrise = dto.Sun?.BaseSunrise ?? d.BaseSunrise,
            BaseSunset = dto.Sun?.BaseSunset ?? d.BaseSunset,
            Climate = climate
        };
    }

    private sealed class FileDto
    {
        public CalendarDto? Calendar { get; set; }
        public SunDto? Sun { get; set; }
        public Dictionary<string, ClimateDto?>? Climate { get; set; }
    }

    private sealed class CalendarDto
    {
        public int? DaysPerSeason { get; set; }
        public string? StartSeason { get; set; }
        public int? StartDay { get; set; }
    }

    private sealed class SunDto
    {
        public float? SunriseEarliest { get; set; }
        public float? SunriseLatest { get; set; }
        public float? SunsetLatest { get; set; }
        public float? SunsetEarliest { get; set; }
        public float? LongestDay { get; set; }
        public float? BaseSunrise { get; set; }
        public float? BaseSunset { get; set; }
    }

    private sealed class ClimateDto
    {
        public float? Clear { get; set; }
        public float? Rain { get; set; }
        public float? Storm { get; set; }
        public float? Snow { get; set; }
        public float? Fog { get; set; }
        public float? TempLowC { get; set; }
        public float? TempHighC { get; set; }
    }
}
