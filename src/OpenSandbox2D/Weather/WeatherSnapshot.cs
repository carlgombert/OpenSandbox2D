namespace OpenSandbox2D.Weather;

/// <summary>Everything a LAN guest needs to mirror the host's weather. Pure.</summary>
public readonly record struct WeatherSnapshot(
    WeatherKind Kind,
    WeatherKind Target,
    float Blend,
    float Cloud,
    float Rain,
    float Snow,
    float Fog,
    float WindX,
    float WindY,
    float Gust,
    float Wetness,
    float Puddles,
    float SnowCover,
    float TemperatureC,
    int StrikeSerial,
    float StrikeDistance,
    int StrikeSeed)
{
    public WeatherFrame ToFrame() => new(
        Kind, Target, Blend, Cloud, Rain, Snow, Fog, WindX, WindY, Gust, 0f, Wetness, Puddles, SnowCover, TemperatureC);
}
