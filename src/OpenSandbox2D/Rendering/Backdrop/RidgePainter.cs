using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Rendering.Backdrop;

/// <summary>
/// One land layer of a backdrop as a looping strip: sharp peaks, rolling hills or a forested ridge.
/// The bottom row sits on the horizon. Light comes from the upper left like every other piece of art,
/// so faces turned west are lit and faces turned east fall into shade. Pure computation: no GPU.
/// </summary>
public static class RidgePainter
{
    /// <summary>Rows painted under the horizon line, so the ground's wavy lip never shows a gap.</summary>
    public const int Below = 8;

    public static PaintedStrip Paint(LayerDef layer, int period)
    {
        var height = layer.Top + 3 + Below;
        var style = layer.Style.Trim().ToLowerInvariant();
        var profile = style switch
        {
            "hills" => Hills(layer, period),
            "forest" => Hills(layer, period),
            _ => Peaks(layer, period)
        };
        var trees = style == "forest" ? Forest(layer, period, profile) : null;
        var top = trees ?? profile;

        var c = layer.Colors;
        var deep = Named(c.Deep, c.Shade);
        var shade = Named(c.Shade, c.Base);
        var basec = Named(c.Base, c.Shade);
        var light = Named(c.Light, c.Base);
        var rim = Named(c.Rim, c.Light);
        var haze = string.IsNullOrWhiteSpace(c.Haze) ? (Color?)null : Palette.Named(c.Haze);
        var snow = string.IsNullOrWhiteSpace(c.Snow) ? (Color?)null : Palette.Named(c.Snow);
        var snowShade = Named(c.SnowShade, c.Snow);
        var ramp = new[] { deep, shade, basec, light };

        var px = new Color[period * height];
        for (var x = 0; x < period; x++)
        {
            var h = top[x];
            for (var y = 0; y < height; y++)
            {
                var hy = height - 1 - Below - y;
                if (hy >= h)
                    continue;
                var depth = h - hy;
                float lightness;
                var slope = 0f;
                if (trees is not null && depth < 4f)
                {
                    // Crown tips: the side of each tree turned to the light is lit.
                    slope = Sample(top, x + 1, period) - Sample(top, x - 1, period);
                    lightness = 0.5f + Math.Clamp(slope * 0.18f, -0.32f, 0.32f) + 0.08f;
                }
                else if (trees is not null)
                {
                    // Under the tips: clumps of crowns, darker deeper into the stand.
                    var n = PeriodicNoise.Value2(x, y, period, 4f, 3f, layer.Seed * 31 + 7);
                    lightness = 0.22f + n * 0.55f - Math.Min(depth, 30f) * 0.006f;
                }
                else
                {
                    var d = 2f + depth * 0.75f;
                    slope = (Sample(profile, x + d, period) - Sample(profile, x - d, period)) / (2f * d);
                    var grain = PeriodicNoise.Value2(x, y, period, 6f, 8f, layer.Seed * 17 + 3) - 0.5f;
                    lightness = 0.5f + Math.Clamp(slope * 1.1f, -0.42f, 0.42f) + grain * (0.12f + layer.Rough * 0.2f);
                }

                var col = Ramp(ramp, lightness, x, y);
                if (depth < 1f && slope >= 0f)
                    col = rim;
                if (snow is { } s && layer.SnowLine > 0 && hy > layer.SnowLine + (PeriodicNoise.Value(x, period, period / 5, layer.Seed + 5) - 0.5f) * 8f)
                    col = slope >= -0.05f ? s : snowShade;
                if (haze is { } hz && layer.HazeRows > 0 && hy < layer.HazeRows)
                {
                    var fade = 1f - Math.Max(0, hy) / (float)layer.HazeRows;
                    if (fade * 0.9f > PeriodicNoise.Bayer(x, y))
                        col = hz;
                }

                px[y * period + x] = col;
            }
        }

        return new PaintedStrip(period, height, px);
    }

    /// <summary>Height above the horizon at each x: overlapping triangular peaks with a rough edge.</summary>
    public static float[] Peaks(LayerDef layer, int period)
    {
        var rng = new Random(layer.Seed * 7919 + 13);
        var span = layer.Top - layer.Bottom;
        var peaks = new List<(float C, float H, float L, float R)>();
        var major = Math.Max(1, layer.Peaks);
        for (var i = 0; i < major; i++)
        {
            var c = (i + 0.25f + (float)rng.NextDouble() * 0.5f) * period / major;
            var h = layer.Bottom + span * (0.72f + (float)rng.NextDouble() * 0.28f);
            peaks.Add((c, h, 0.42f + (float)rng.NextDouble() * 0.4f, 0.42f + (float)rng.NextDouble() * 0.4f));
        }

        for (var i = 0; i < major * 2; i++)
        {
            var c = (float)rng.NextDouble() * period;
            var h = layer.Bottom + span * (0.3f + (float)rng.NextDouble() * 0.38f);
            peaks.Add((c, h, 0.5f + (float)rng.NextDouble() * 0.5f, 0.5f + (float)rng.NextDouble() * 0.5f));
        }

        var outH = new float[period];
        for (var x = 0; x < period; x++)
        {
            var h = layer.Bottom + span * 0.18f * PeriodicNoise.Value(x, period, major * 3, layer.Seed);
            foreach (var p in peaks)
            {
                var off = PeriodicNoise.LoopOffset(x, p.C, period);
                var v = p.H - MathF.Abs(off) * (off < 0 ? p.L : p.R);
                if (v > h)
                    h = v;
            }

            var frac = Math.Clamp((h - layer.Bottom) / Math.Max(1f, span), 0f, 1f);
            h += (PeriodicNoise.Value(x, period, Math.Max(4, period / 7), layer.Seed + 1) - 0.5f) * layer.Rough * 9f * (0.4f + frac);
            h += (PeriodicNoise.Value(x, period, Math.Max(4, period / 3), layer.Seed + 2) - 0.5f) * layer.Rough * 3f;
            outH[x] = Math.Clamp(h, 1f, layer.Top);
        }

        return outH;
    }

    /// <summary>Rolling swells for hills and the ground under a forest.</summary>
    public static float[] Hills(LayerDef layer, int period)
    {
        var span = layer.Top - layer.Bottom;
        var cells = Math.Max(1, layer.Peaks);
        var outH = new float[period];
        for (var x = 0; x < period; x++)
        {
            var n = 0.65f * PeriodicNoise.Value(x, period, cells, layer.Seed) +
                    0.35f * PeriodicNoise.Value(x, period, cells * 3, layer.Seed + 1);
            var h = layer.Bottom + span * 0.75f * n;
            h += (PeriodicNoise.Value(x, period, Math.Max(4, period / 6), layer.Seed + 2) - 0.5f) * layer.Rough * 4f;
            outH[x] = Math.Clamp(h, 1f, layer.Top);
        }

        return outH;
    }

    /// <summary>Pines and round crowns standing on the hill line; returns the combined silhouette.</summary>
    private static float[] Forest(LayerDef layer, int period, float[] ground)
    {
        var rng = new Random(layer.Seed * 104729 + 5);
        var span = layer.Top - layer.Bottom;
        var top = (float[])ground.Clone();
        var x = 0f;
        while (x < period)
        {
            var xc = x;
            var baseH = Sample(ground, xc, period) - 2f;
            if (rng.NextDouble() < 0.62)
            {
                // Spruce: stepped triangle.
                var t = span * 0.22f + (float)rng.NextDouble() * span * 0.3f;
                var halfW = 2.5f + (float)rng.NextDouble() * 2.2f;
                for (var dx = -(int)MathF.Ceiling(halfW); dx <= (int)MathF.Ceiling(halfW); dx++)
                {
                    var u = MathF.Abs(dx) / halfW;
                    if (u > 1f)
                        continue;
                    var v = baseH + t * (1f - u);
                    // Branch tiers: notch every few pixels so the edge reads as boughs, not a smooth cone.
                    if (((int)(v) & 3) == 0 && MathF.Abs(dx) > 0)
                        v -= 1f;
                    Raise(top, (int)MathF.Round(xc) + dx, v, period);
                }

                x += halfW * 1.1f + (float)rng.NextDouble() * 2.5f;
            }
            else
            {
                // Broadleaf: a round crown.
                var r = 2.5f + (float)rng.NextDouble() * 3f;
                var cy = baseH + r * 0.9f + (float)rng.NextDouble() * span * 0.1f;
                for (var dx = -(int)MathF.Ceiling(r); dx <= (int)MathF.Ceiling(r); dx++)
                {
                    var q = r * r - dx * dx;
                    if (q < 0f)
                        continue;
                    Raise(top, (int)MathF.Round(xc) + dx, cy + MathF.Sqrt(q), period);
                }

                x += r * 1.3f + (float)rng.NextDouble() * 2f;
            }
        }

        for (var i = 0; i < period; i++)
            top[i] = Math.Clamp(top[i], 1f, layer.Top);
        return top;
    }

    private static void Raise(float[] top, int x, float v, int period)
    {
        var i = PeriodicNoise.Mod(x, period);
        if (v > top[i])
            top[i] = v;
    }

    private static float Sample(float[] h, float x, int period)
    {
        var w = PeriodicNoise.Wrap(x, period);
        var i0 = (int)w;
        var i1 = (i0 + 1) % period;
        var t = w - i0;
        return h[i0 % period] + (h[i1] - h[i0 % period]) * t;
    }

    /// <summary>Pick a ramp step for a lightness in 0..1, dithering only near the step edges.</summary>
    private static Color Ramp(Color[] ramp, float lightness, int x, int y)
    {
        var f = Math.Clamp(lightness, 0f, 0.999f) * ramp.Length;
        var i0 = (int)f;
        var frac = f - i0;
        var edge = Math.Clamp((frac - 0.5f) * 2.6f + 0.5f, 0f, 1f);
        if (i0 + 1 < ramp.Length && edge > PeriodicNoise.Bayer(x, y))
            i0++;
        return ramp[Math.Clamp(i0, 0, ramp.Length - 1)];
    }

    private static Color Named(string name, string fallback) =>
        Palette.Named(string.IsNullOrWhiteSpace(name) ? fallback : name);
}
