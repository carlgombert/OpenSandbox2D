using OpenSandbox2D.Seasons;

namespace OpenSandbox2D.Weather;

/// <summary>
/// Bridges the Seasons calendar (<see cref="ISeasonSource"/>) into <see cref="IClimate"/> so Spring, Summer, Fall
/// and Winter drive weather odds and air temperature. Pure and deterministic.
/// </summary>
public sealed class SeasonClimate : IClimate
{
    private readonly ISeasonSource _seasons;

    public SeasonClimate(ISeasonSource seasons) => _seasons = seasons;

    /// <summary>A climate pinned to one season's odds (no calendar), e.g. for a bare <see cref="WeatherSim"/>.</summary>
    public static IClimate Fixed(Season season, ClimateOdds odds) => new PinnedSeason(season, odds);

    public ClimateSample Sample(int day, float hour)
    {
        var season = _seasons.CurrentSeason;
        var src = _seasons.Climate;
        return FromSeasonOdds(season, src, day, hour);
    }

    /// <summary>Pure conversion from seasonal <see cref="ClimateOdds"/> and time-of-day to <see cref="ClimateSample"/>.</summary>
    public static ClimateSample FromSeasonOdds(Season season, ClimateOdds src, int day, float hour)
    {
        // Coldest near 05:00, warmest near 15:00, plus a tiny deterministic day-to-day drift.
        var mean = (src.TempLowC + src.TempHighC) * 0.5f;
        var swing = MathF.Max(1f, (src.TempHighC - src.TempLowC) * 0.5f);
        var dayDrift = (PuddleSites.Unit(PuddleSites.Hash(day, (int)season, 0x1a2b3c)) - 0.5f) * 3.0f;
        var temp = mean + dayDrift + swing * MathF.Cos((hour - 15f) / 24f * MathF.Tau);

        // Split seasonal Clear/Rain into fine-grained weather kinds (overcast, light rain, heavy rain).
        var clearShare = season switch
        {
            Season.Summer => 0.76f,
            Season.Spring => 0.64f,
            Season.Fall => 0.56f,
            Season.Winter => 0.52f,
            _ => 0.65f
        };
        var clear = src.Clear * clearShare;
        var overcast = src.Clear * (1f - clearShare) + src.Rain * 0.15f;
        var lightRain = src.Rain * 0.62f;
        var heavyRain = src.Rain * 0.38f;
        var storm = src.Storm;
        var snow = src.Snow;

        // Fog peaks in cool early morning (3:00..9:30) and eases at midday.
        var dawn = Bump(hour, 6f, 3.5f);
        var fog = src.Fog * (0.45f + 2.2f * dawn);

        var odds = new WeatherOdds(
            Clear: clear,
            Overcast: overcast,
            LightRain: lightRain,
            HeavyRain: heavyRain,
            Thunderstorm: storm,
            Fog: fog,
            Snow: snow);

        return new ClimateSample(temp, odds, SeasonNames.Display(season));
    }

    private static float Bump(float hour, float center, float halfWidth)
    {
        var d = MathF.Abs(hour - center);
        d = MathF.Min(d, 24f - d);
        var u = Math.Clamp(1f - d / halfWidth, 0f, 1f);
        return u * u * (3f - 2f * u);
    }

    private sealed class PinnedSeason : IClimate
    {
        private readonly Season _season;
        private readonly ClimateOdds _odds;

        public PinnedSeason(Season season, ClimateOdds odds)
        {
            _season = season;
            _odds = odds;
        }

        public ClimateSample Sample(int day, float hour) => FromSeasonOdds(_season, _odds, day, hour);
    }
}
