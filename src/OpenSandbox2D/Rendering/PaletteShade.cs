using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Rendering;

/// <summary>
/// Darker / lighter neighbours inside the palette, so baked shading never
/// leaves the palette (a multiply would). Cached per color.
/// </summary>
public static class PaletteShade
{
    private static readonly Dictionary<uint, Color> DarkCache = new();
    private static readonly Dictionary<uint, Color> LightCache = new();
    private static readonly object Gate = new();

    public static Color Darker(Color c)
    {
        lock (Gate)
        {
            if (DarkCache.TryGetValue(c.PackedValue, out var hit))
                return hit;
            var d = Search(c, 0.8f, 0.8f, 0.86f, darker: true);
            DarkCache[c.PackedValue] = d;
            return d;
        }
    }

    public static Color Lighter(Color c)
    {
        lock (Gate)
        {
            if (LightCache.TryGetValue(c.PackedValue, out var hit))
                return hit;
            var l = Search(c, 1.16f, 1.16f, 1.12f, darker: false);
            LightCache[c.PackedValue] = l;
            return l;
        }
    }

    public static void ClearCache()
    {
        lock (Gate)
        {
            DarkCache.Clear();
            LightCache.Clear();
        }
    }

    private static Color Search(Color c, float fr, float fg, float fb, bool darker)
    {
        var tr = Math.Min(255f, c.R * fr + (darker ? 0 : 6));
        var tg = Math.Min(255f, c.G * fg + (darker ? 0 : 6));
        var tb = Math.Min(255f, c.B * fb + (darker ? 0 : 6));
        var own = Lum(c);
        var best = c;
        var bestD = float.MaxValue;
        foreach (var p in Palette.All)
        {
            var l = Lum(p);
            if (darker ? l >= own - 1f : l <= own + 1f)
                continue;
            var dr = p.R - tr;
            var dg = p.G - tg;
            var db = p.B - tb;
            var d = 2 * dr * dr + 4 * dg * dg + 3 * db * db;
            if (d < bestD)
            {
                bestD = d;
                best = p;
            }
        }

        return best;
    }

    private static float Lum(Color c) => 0.299f * c.R + 0.587f * c.G + 0.114f * c.B;
}
