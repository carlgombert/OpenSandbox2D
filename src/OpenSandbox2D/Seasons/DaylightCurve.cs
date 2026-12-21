namespace OpenSandbox2D.Seasons;

/// <summary>
/// Seasonal day length for the existing lighting keyframes: maps the real hour to the hour the keyframes were
/// authored for, so dawn lands on today's sunrise and dusk on today's sunset. Piecewise linear and monotonic. Pure.
/// </summary>
public static class DaylightCurve
{
    public static float ToBaseHour(float hour, SunTimes sun, float baseSunrise, float baseSunset)
    {
        hour = ((hour % 24f) + 24f) % 24f;
        var rise = Math.Clamp(sun.Sunrise, 0.5f, 23f);
        var set = Math.Clamp(sun.Sunset, rise + 0.5f, 23.5f);
        if (hour <= rise)
            return Lerp(0f, baseSunrise, hour / rise);
        if (hour <= set)
            return Lerp(baseSunrise, baseSunset, (hour - rise) / (set - rise));
        return Lerp(baseSunset, 24f, (hour - set) / (24f - set));
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
}
