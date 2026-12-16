namespace OpenSandbox2D.Rendering;

/// <summary>Deterministic hash / value noise for baked ground (no RNG state).</summary>
public static class GroundNoise
{
    public static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            var h = (uint)(x * 374761393 + y * 668265263 + seed * 1013904223);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / (float)0x1000000;
        }
    }

    public static float Value(float x, float y, int seed)
    {
        var xi = (int)MathF.Floor(x);
        var yi = (int)MathF.Floor(y);
        var xf = x - xi;
        var yf = y - yi;
        var u = xf * xf * (3 - 2 * xf);
        var v = yf * yf * (3 - 2 * yf);
        var a = Hash(xi, yi, seed);
        var b = Hash(xi + 1, yi, seed);
        var c = Hash(xi, yi + 1, seed);
        var d = Hash(xi + 1, yi + 1, seed);
        return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
    }

    /// <summary>Two-octave value noise in [0,1].</summary>
    public static float Fbm2(float x, float y, int seed) =>
        (Value(x, y, seed) * 2f + Value(x * 2.03f, y * 2.03f, seed + 31)) / 3f;

    private static readonly int[] Bayer4 = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

    /// <summary>Ordered-dither threshold in [0,1).</summary>
    public static float Bayer(int x, int y) => (Bayer4[((y & 3) << 2) | (x & 3)] + 0.5f) / 16f;
}
