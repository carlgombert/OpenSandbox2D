namespace OpenSandbox2D.Rendering.Backdrop;

/// <summary>Value noise that wraps every <c>period</c> pixels in x, so painted strips tile seamlessly.</summary>
public static class PeriodicNoise
{
    public static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            var h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / (float)0x1000000;
        }
    }

    /// <summary>Smooth 1D noise in [0,1]; <paramref name="cells"/> lattice cells per period.</summary>
    public static float Value(float x, int period, int cells, int seed)
    {
        cells = Math.Max(1, cells);
        var f = Wrap(x, period) / period * cells;
        var i0 = (int)MathF.Floor(f);
        var t = Smooth(f - i0);
        var a = Hash(Mod(i0, cells), 0, seed);
        var b = Hash(Mod(i0 + 1, cells), 0, seed);
        return a + (b - a) * t;
    }

    /// <summary>Smooth 2D noise in [0,1], wrapping in x only. Cell size in pixels.</summary>
    public static float Value2(float x, float y, int period, float cellW, float cellH, int seed)
    {
        var cells = Math.Max(1, (int)MathF.Round(period / cellW));
        var fx = Wrap(x, period) / period * cells;
        var fy = y / cellH;
        var x0 = (int)MathF.Floor(fx);
        var y0 = (int)MathF.Floor(fy);
        var tx = Smooth(fx - x0);
        var ty = Smooth(fy - y0);
        var a = Hash(Mod(x0, cells), y0, seed);
        var b = Hash(Mod(x0 + 1, cells), y0, seed);
        var c = Hash(Mod(x0, cells), y0 + 1, seed);
        var d = Hash(Mod(x0 + 1, cells), y0 + 1, seed);
        var top = a + (b - a) * tx;
        var bottom = c + (d - c) * tx;
        return top + (bottom - top) * ty;
    }

    /// <summary>Shortest distance between two x positions on a loop of length <paramref name="period"/>.</summary>
    public static float LoopDistance(float a, float b, int period)
    {
        var d = MathF.Abs(Wrap(a - b, period));
        return MathF.Min(d, period - d);
    }

    /// <summary>Signed offset from <paramref name="b"/> to <paramref name="a"/> on the loop, in (-period/2, period/2].</summary>
    public static float LoopOffset(float a, float b, int period)
    {
        var d = Wrap(a - b, period);
        return d > period / 2f ? d - period : d;
    }

    public static float Wrap(float x, int period)
    {
        var r = x % period;
        return r < 0 ? r + period : r;
    }

    public static int Mod(int x, int m)
    {
        var r = x % m;
        return r < 0 ? r + m : r;
    }

    /// <summary>Bayer 4x4 ordered-dither threshold in (0,1).</summary>
    public static float Bayer(int x, int y)
    {
        ReadOnlySpan<byte> m = stackalloc byte[] { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
        return (m[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;
    }

    private static float Smooth(float t) => t * t * (3f - 2f * t);
}
