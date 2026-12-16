using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Rendering;

/// <summary>
/// Shrinks a full-size map picture for the map tab. Each output pixel averages its block, then snaps
/// to the nearest palette colour, so the small map stays in the game's palette instead of going muddy.
/// </summary>
public static class MinimapImage
{
    public static Color[] Downsample(Color[] src, int width, int height, int divisor, IReadOnlyList<Color> palette,
        out int outWidth, out int outHeight)
    {
        if (divisor <= 1)
        {
            outWidth = width;
            outHeight = height;
            return (Color[])src.Clone();
        }

        outWidth = Math.Max(1, width / divisor);
        outHeight = Math.Max(1, height / divisor);
        var dst = new Color[outWidth * outHeight];
        var cache = new Dictionary<int, Color>();
        var n = divisor * divisor;
        for (var oy = 0; oy < outHeight; oy++)
        for (var ox = 0; ox < outWidth; ox++)
        {
            int r = 0, g = 0, b = 0;
            for (var y = 0; y < divisor; y++)
            {
                var row = (oy * divisor + y) * width + ox * divisor;
                for (var x = 0; x < divisor; x++)
                {
                    var c = src[row + x];
                    r += c.R;
                    g += c.G;
                    b += c.B;
                }
            }

            dst[oy * outWidth + ox] = Nearest(new Color(r / n, g / n, b / n), palette, cache);
        }

        return dst;
    }

    /// <summary>Nearest palette colour (weighted RGB distance), cached at 5 bits per channel.</summary>
    public static Color Nearest(Color c, IReadOnlyList<Color> palette, Dictionary<int, Color> cache)
    {
        if (palette.Count == 0)
            return c;
        var key = (c.R >> 3) << 10 | (c.G >> 3) << 5 | (c.B >> 3);
        if (cache.TryGetValue(key, out var hit))
            return hit;

        var best = palette[0];
        var bestD = int.MaxValue;
        foreach (var p in palette)
        {
            int dr = c.R - p.R, dg = c.G - p.G, db = c.B - p.B;
            var d = 3 * dr * dr + 4 * dg * dg + 2 * db * db;
            if (d < bestD)
            {
                bestD = d;
                best = p;
            }
        }

        cache[key] = best;
        return best;
    }
}
