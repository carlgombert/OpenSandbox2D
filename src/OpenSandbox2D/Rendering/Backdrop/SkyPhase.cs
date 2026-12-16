namespace OpenSandbox2D.Rendering.Backdrop;

/// <summary>
/// How much of the day, dusk and night skies show at an hour (the three weights sum to 1),
/// and the land tint from keyframes. Pure math: no MonoGame types.
/// </summary>
public static class SkyPhase
{
    // Matches content/data/lighting.json: dark until 5, full day by 7, sunset around 19, night by 21.
    private const float DawnStart = 4.5f;
    private const float DawnPeak = 6f;
    private const float DayStart = 7.5f;
    private const float DuskStart = 17.5f;
    private const float DuskPeak = 19.2f;
    private const float NightStart = 21f;

    public readonly record struct Weights(float Day, float Dusk, float Night);

    public static Weights At(float hour)
    {
        var h = TimeOfDayLighting.NormalizeHour(hour);
        if (h < DawnStart || h >= NightStart)
            return new Weights(0f, 0f, 1f);
        if (h < DawnPeak)
        {
            var t = Smooth((h - DawnStart) / (DawnPeak - DawnStart));
            return new Weights(0f, t, 1f - t);
        }

        if (h < DayStart)
        {
            var t = Smooth((h - DawnPeak) / (DayStart - DawnPeak));
            return new Weights(t, 1f - t, 0f);
        }

        if (h < DuskStart)
            return new Weights(1f, 0f, 0f);
        if (h < DuskPeak)
        {
            var t = Smooth((h - DuskStart) / (DuskPeak - DuskStart));
            return new Weights(1f - t, t, 0f);
        }

        var n = Smooth((h - DuskPeak) / (NightStart - DuskPeak));
        return new Weights(0f, 1f - n, n);
    }

    /// <summary>
    /// Alphas for drawing day, then dusk over it, then night over that, so the result is the weighted mix.
    /// </summary>
    public static (float DuskAlpha, float NightAlpha) LayerAlphas(Weights w)
    {
        var dayDusk = w.Day + w.Dusk;
        var dusk = dayDusk <= 0.0001f ? 1f : w.Dusk / dayDusk;
        return (dusk, w.Night);
    }

    /// <summary>Linear tint between keyframes, wrapping midnight. Empty keys mean white.</summary>
    public static (float R, float G, float B) Tint(IReadOnlyList<TintKey> keys, float hour)
    {
        if (keys.Count == 0)
            return (1f, 1f, 1f);
        var h = TimeOfDayLighting.NormalizeHour(hour);
        var sorted = keys.OrderBy(k => k.Hour).ToList();
        var prev = sorted[^1];
        var prevHour = prev.Hour - 24f;
        foreach (var key in sorted)
        {
            if (key.Hour >= h)
            {
                var span = key.Hour - prevHour;
                var t = span <= 0.0001f ? 1f : (h - prevHour) / span;
                return (Lerp(prev.Color, key.Color, 0, t), Lerp(prev.Color, key.Color, 1, t), Lerp(prev.Color, key.Color, 2, t));
            }

            prev = key;
            prevHour = key.Hour;
        }

        var first = sorted[0];
        var spanWrap = first.Hour + 24f - prevHour;
        var tw = spanWrap <= 0.0001f ? 1f : (h - prevHour) / spanWrap;
        return (Lerp(prev.Color, first.Color, 0, tw), Lerp(prev.Color, first.Color, 1, tw), Lerp(prev.Color, first.Color, 2, tw));
    }

    private static float Lerp(float[] a, float[] b, int i, float t)
    {
        var x = i < a.Length ? a[i] : 1f;
        var y = i < b.Length ? b[i] : 1f;
        return Math.Clamp(x + (y - x) * t, 0f, 1f);
    }

    private static float Smooth(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
