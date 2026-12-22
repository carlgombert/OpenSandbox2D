namespace OpenSandbox2D.Weather;

/// <summary>Relative odds of each weather kind starting next. Weights need not sum to 1. Pure.</summary>
public readonly record struct WeatherOdds(
    float Clear,
    float Overcast,
    float LightRain,
    float HeavyRain,
    float Thunderstorm,
    float Fog,
    float Snow)
{
    public float Weight(WeatherKind kind) => Math.Max(0f, kind switch
    {
        WeatherKind.Clear => Clear,
        WeatherKind.Overcast => Overcast,
        WeatherKind.LightRain => LightRain,
        WeatherKind.HeavyRain => HeavyRain,
        WeatherKind.Thunderstorm => Thunderstorm,
        WeatherKind.Fog => Fog,
        WeatherKind.Snow => Snow,
        _ => 0f
    });

    public float Total
    {
        get
        {
            var sum = 0f;
            foreach (var k in WeatherKinds.All)
                sum += Weight(k);
            return sum;
        }
    }
}

/// <summary>What the sky is likely to do right now, and how cold it is.</summary>
/// <param name="TemperatureC">Air temperature. Precipitation below ~1 °C falls as snow; snow cover melts above it.</param>
/// <param name="Odds">Weights for the next spell.</param>
/// <param name="Name">Short label for the debug console (a season name, for example).</param>
public readonly record struct ClimateSample(float TemperatureC, WeatherOdds Odds, string Name = "");

/// <summary>
/// What the weather simulation asks each frame. In the game this is always <see cref="SeasonClimate"/>, which reads
/// the Seasons calendar (<see cref="OpenSandbox2D.Seasons.ISeasonSource"/>); tests use <see cref="FixedClimate"/>.
/// Must be pure and deterministic for a given day and hour (the host and a replay must agree).
/// </summary>
public interface IClimate
{
    ClimateSample Sample(int day, float hour);
}

/// <summary>Climate that always says the same thing. Handy for tests and the console.</summary>
public sealed class FixedClimate : IClimate
{
    private readonly ClimateSample _sample;
    public FixedClimate(ClimateSample sample) => _sample = sample;
    public ClimateSample Sample(int day, float hour) => _sample;
}
