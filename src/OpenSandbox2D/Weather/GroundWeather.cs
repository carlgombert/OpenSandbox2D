namespace OpenSandbox2D.Weather;

/// <summary>
/// What weather leaves on the ground, integrated over game hours: a wet sheen that comes fast and dries in an hour
/// or two, puddles that need real rain and linger, and snow that settles below freezing and melts above it. Pure.
/// </summary>
public struct GroundWeather
{
    public float Wetness;
    public float Puddles;
    public float SnowCover;

    public void Advance(float hours, float rain, float snow, float cloud, float wind, float temperatureC)
    {
        if (hours <= 0f)
            return;
        rain = Math.Clamp(rain, 0f, 1f);
        snow = Math.Clamp(snow, 0f, 1f);

        // Wetness: soaks in fast (~15 game minutes of steady rain), dries faster under sun and wind.
        if (rain > 0.03f)
            Wetness += rain * 4f * hours;
        else
        {
            var dry = 0.35f + 0.6f * (1f - cloud) + 0.3f * wind + Math.Max(0f, temperatureC - 10f) * 0.02f;
            Wetness = Math.Max(0f, Wetness - dry * hours);
        }

        // Melting snow wets the ground too.
        var melt = temperatureC > 1f ? (temperatureC - 1f) * 0.07f + rain * 0.5f : 0f;
        if (melt > 0f && SnowCover > 0f)
            Wetness += Math.Min(SnowCover, melt * hours) * 2f;

        // Puddles: need more than a drizzle, fill over about an hour of downpour, linger after the sheen is gone.
        if (rain > 0.25f)
            Puddles += (rain - 0.2f) * 1.25f * hours;
        else
        {
            var dry = 0.12f + 0.25f * (1f - cloud) + 0.12f * wind + Math.Max(0f, temperatureC - 10f) * 0.01f;
            Puddles -= dry * hours;
        }

        // Snow: settles only when cold; a little sticks around 0..2 °C.
        if (snow > 0.02f && temperatureC < 2f)
        {
            var stick = temperatureC <= 0f ? 1f : 1f - temperatureC / 2f;
            SnowCover += snow * 0.7f * stick * hours;
        }

        if (melt > 0f)
            SnowCover -= melt * hours;

        Wetness = Math.Clamp(Wetness, 0f, 1f);
        Puddles = Math.Clamp(Puddles, 0f, 1f);
        SnowCover = Math.Clamp(SnowCover, 0f, 1f);
    }
}
