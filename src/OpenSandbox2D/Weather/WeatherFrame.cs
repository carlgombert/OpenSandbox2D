namespace OpenSandbox2D.Weather;

/// <summary>
/// The weather this frame, already blended between spells. Everything renderers, audio and lighting read. Pure.
/// </summary>
public readonly record struct WeatherFrame(
    WeatherKind Kind,
    WeatherKind Target,
    float Blend,
    float Cloud,
    float Rain,
    float Snow,
    float Fog,
    /// <summary>Signed wind along screen X, about -1.6..1.6 with gusts (positive blows east).</summary>
    float WindX,
    /// <summary>Signed wind along screen Y (positive blows south), smaller than <see cref="WindX"/>.</summary>
    float WindY,
    /// <summary>Current gust strength 0..1 on top of the base wind.</summary>
    float Gust,
    /// <summary>Lightning flash brightness 0..1.</summary>
    float Flash,
    float Wetness,
    float Puddles,
    float SnowCover,
    float TemperatureC)
{
    public static WeatherFrame Calm { get; } = new(
        WeatherKind.Clear, WeatherKind.Clear, 1f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 14f);

    /// <summary>Total wind speed, 0..~1.6.</summary>
    public float WindSpeed => MathF.Sqrt(WindX * WindX + WindY * WindY);

    public float Precipitation => MathF.Max(Rain, Snow);
}
