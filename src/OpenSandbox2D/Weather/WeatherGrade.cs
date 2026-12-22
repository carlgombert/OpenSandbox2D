using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.Weather;

/// <summary>
/// How weather changes the time-of-day light: clouds dim, cool and desaturate it and soften sun shadows (lower
/// daylight), snow on the ground bounces a little back, and lightning floods it blue-white. Pure.
/// </summary>
public static class WeatherGrade
{
    private const float FlashR = 0.86f;
    private const float FlashG = 0.9f;
    private const float FlashB = 1f;

    public static LightingSample Apply(in LightingSample s, in WeatherFrame f, bool indoor)
    {
        if (indoor)
        {
            // Only the flash gets in, through the windows; a dark sky dims the room a touch.
            var dimIn = 1f - 0.08f * f.Cloud * s.Daylight;
            var flashIn = f.Flash * 0.22f;
            return s with
            {
                AmbientR = Lerp(s.AmbientR, FlashR, flashIn),
                AmbientG = Lerp(s.AmbientG, FlashG, flashIn),
                AmbientB = Lerp(s.AmbientB, FlashB, flashIn),
                Intensity = s.Intensity * dimIn + flashIn * 0.3f
            };
        }

        var cloud = Math.Clamp(f.Cloud, 0f, 1f);
        var rain = Math.Clamp(f.Precipitation, 0f, 1f);
        var fog = Math.Clamp(f.Fog, 0f, 1f);
        // Dimming matters most by day: a night sky is already dark.
        var dayWeight = 0.35f + 0.65f * Math.Clamp(s.Daylight, 0f, 1f);
        var dim = (cloud * 0.26f + rain * 0.1f + fog * 0.05f) * dayWeight;
        var bounce = 1f + 0.07f * Math.Clamp(f.SnowCover, 0f, 1f) * s.Daylight;

        // Overcast light is cool and flat: pull red/green down a little relative to blue.
        var cool = cloud * 0.6f + rain * 0.4f;
        var r = s.AmbientR * (1f - 0.1f * cool);
        var g = s.AmbientG * (1f - 0.04f * cool);
        var b = Math.Min(1f, s.AmbientB * (1f + 0.04f * cool));
        // Fog lifts the darks toward a pale grey.
        r = Lerp(r, 0.85f, fog * 0.12f);
        g = Lerp(g, 0.87f, fog * 0.12f);
        b = Lerp(b, 0.9f, fog * 0.12f);

        var flash = Math.Clamp(f.Flash, 0f, 1f);
        var intensity = s.Intensity * (1f - dim) * bounce;
        return new LightingSample(
            Lerp(r, FlashR, flash * 0.85f),
            Lerp(g, FlashG, flash * 0.85f),
            Lerp(b, FlashB, flash * 0.85f),
            Lerp(intensity, 1.15f, flash * 0.8f),
            Daylight(s.Daylight, f),
            new GradeParams(
                s.Grade.Temperature - 0.15f * cool,
                s.Grade.Saturation * (1f - 0.3f * cloud - 0.15f * fog),
                s.Grade.Contrast * (1f - 0.08f * cloud - 0.15f * fog)));
    }

    /// <summary>
    /// Daylight as the renderer sees it: sun shadows fade under cloud and fog; at night nothing changes. Heavy rain
    /// and thunderstorms drop daylight below the street-lamp threshold (0.55) so lamps turn on even at midday, while
    /// snow and bright fog stay above it at noon.
    /// </summary>
    public static float Daylight(float daylight, in WeatherFrame f)
    {
        var shade = 0.36f * Math.Clamp(f.Cloud, 0f, 1f)
                    + 0.14f * Math.Clamp(f.Fog, 0f, 1f)
                    + 0.28f * Math.Clamp(f.Rain, 0f, 1f)
                    + 0.08f * Math.Clamp(f.Snow, 0f, 1f);
        return Math.Clamp(daylight * (1f - Math.Min(0.75f, shade)), 0f, 1f);
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * Math.Clamp(t, 0f, 1f);
}
