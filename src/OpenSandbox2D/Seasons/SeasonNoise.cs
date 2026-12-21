namespace OpenSandbox2D.Seasons;

/// <summary>Deterministic hash and smooth value noise for the seasonal art. Pure.</summary>
public static class SeasonNoise
{
    public static uint Hash(int x, int y, int seed)
    {
        unchecked
        {
            var h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }
    }

    /// <summary>White noise in [0, 1).</summary>
    public static float Hash01(int x, int y, int seed) => (Hash(x, y, seed) & 0xFFFFFF) / 16777216f;

    /// <summary>Smooth value noise in [0, 1) with features about <paramref name="scale"/> pixels wide.</summary>
    public static float Value(float x, float y, float scale, int seed)
    {
        if (scale <= 1f)
            return Hash01((int)MathF.Floor(x), (int)MathF.Floor(y), seed);
        var fx = x / scale;
        var fy = y / scale;
        var x0 = (int)MathF.Floor(fx);
        var y0 = (int)MathF.Floor(fy);
        var tx = Smooth(fx - x0);
        var ty = Smooth(fy - y0);
        var a = Hash01(x0, y0, seed);
        var b = Hash01(x0 + 1, y0, seed);
        var c = Hash01(x0, y0 + 1, seed);
        var d = Hash01(x0 + 1, y0 + 1, seed);
        var top = a + (b - a) * tx;
        var bottom = c + (d - c) * tx;
        return top + (bottom - top) * ty;
    }

    /// <summary>Two octaves of value noise: clumps with ragged edges.</summary>
    public static float Clumps(float x, float y, float scale, int seed) =>
        Value(x, y, scale, seed) * 0.7f + Value(x, y, MathF.Max(1f, scale * 0.4f), seed + 101) * 0.3f;

    private static float Smooth(float t) => t * t * (3f - 2f * t);
}
