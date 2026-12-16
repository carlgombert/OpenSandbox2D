using System.Text;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Save;

/// <summary>Shrinks a frame to a palette-index thumbnail for a save slot, and turns one back into a sprite.</summary>
public static class SaveThumbnail
{
    public const int Width = 96;
    public const int Height = 54;

    /// <summary>Box-filter <paramref name="frame"/> (w×h) down to 96×54 and snap each pixel to the nearest palette colour.</summary>
    public static SavedThumbnail FromFrame(Color[] frame, int w, int h)
    {
        var palette = Palette.All;
        var sb = new StringBuilder(Width * Height * 2);
        var cache = new Dictionary<int, int>();
        for (var ty = 0; ty < Height; ty++)
        {
            var y0 = ty * h / Height;
            var y1 = Math.Max(y0 + 1, (ty + 1) * h / Height);
            for (var tx = 0; tx < Width; tx++)
            {
                var x0 = tx * w / Width;
                var x1 = Math.Max(x0 + 1, (tx + 1) * w / Width);
                int r = 0, g = 0, b = 0, n = 0;
                for (var y = y0; y < y1; y++)
                for (var x = x0; x < x1; x++)
                {
                    var c = frame[y * w + x];
                    r += c.R; g += c.G; b += c.B; n++;
                }

                var key = (r / n >> 2 << 12) | (g / n >> 2 << 6) | (b / n >> 2);
                if (!cache.TryGetValue(key, out var idx))
                {
                    idx = Nearest(palette, r / n, g / n, b / n);
                    cache[key] = idx;
                }

                sb.Append(idx.ToString("x2"));
            }
        }

        return new SavedThumbnail { Width = Width, Height = Height, Indices = sb.ToString() };
    }

    /// <summary>Thumbnail pixels as palette colours, ready for <see cref="SpriteDef"/>.</summary>
    public static Color[] ToPixels(SavedThumbnail thumb)
    {
        var palette = Palette.All;
        var px = new Color[thumb.Width * thumb.Height];
        for (var i = 0; i < px.Length; i++)
        {
            var idx = thumb.IndexAt(i);
            px[i] = idx < palette.Count ? palette[idx] : Color.Black;
        }

        return px;
    }

    private static int Nearest(IReadOnlyList<Color> palette, int r, int g, int b)
    {
        var best = 0;
        var bestD = int.MaxValue;
        for (var i = 0; i < Math.Min(256, palette.Count); i++)
        {
            var c = palette[i];
            // weighted RGB distance (green matters most to the eye)
            var dr = c.R - r;
            var dg = c.G - g;
            var db = c.B - b;
            var d = dr * dr * 3 + dg * dg * 4 + db * db * 2;
            if (d < bestD)
            {
                bestD = d;
                best = i;
            }
        }

        return best;
    }
}
