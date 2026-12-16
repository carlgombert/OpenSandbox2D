using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Rendering.Backdrop;

/// <summary>
/// Sky pieces as palette pixels: a dithered gradient per time of day, puffy clouds on a looping strip,
/// the moon, and a fixed star field. Pure computation: no GPU.
/// </summary>
public static class SkyPainter
{
    /// <summary>Gradient tile (64 px wide, repeats) from the first ramp color at the top to the last at the bottom.</summary>
    public static PaintedStrip Gradient(IReadOnlyList<string> ramp, int height, float curve = 1f)
    {
        const int width = 64;
        height = Math.Max(1, height);
        var colors = ramp.Select(Palette.Named).ToArray();
        var px = new Color[width * height];
        if (colors.Length == 0)
            return new PaintedStrip(width, height, px);

        for (var y = 0; y < height; y++)
        {
            var t = height == 1 ? 1f : y / (float)(height - 1);
            var f = MathF.Pow(t, Math.Max(0.2f, curve)) * (colors.Length - 1);
            var i0 = Math.Min((int)MathF.Floor(f), colors.Length - 1);
            var frac = f - i0;
            // Dither only in a narrow band around each step, like hand-placed pixel art banding.
            var edge = Math.Clamp((frac - 0.5f) * 3.2f + 0.5f, 0f, 1f);
            for (var x = 0; x < width; x++)
            {
                var pick = i0 + 1 < colors.Length && edge > PeriodicNoise.Bayer(x, y) ? i0 + 1 : i0;
                px[y * width + x] = colors[pick];
            }
        }

        return new PaintedStrip(width, height, px);
    }

    /// <summary>Clouds on a strip that loops every <paramref name="period"/> pixels.</summary>
    public static PaintedStrip Clouds(CloudsDef def, int period, int seed)
    {
        var height = Math.Max(def.Bottom + 4, 8);
        // Per pixel: how lit it is (-1 none), from the puff that covers it; later (front) puffs win.
        var lit = new float[period * height];
        Array.Fill(lit, -1f);
        var floorOf = new int[period * height];
        var rng = new Random(seed);
        var count = Math.Max(0, def.Count);
        for (var c = 0; c < count; c++)
        {
            // Spread clouds round the loop, jittered, so they never clump in one spot.
            var cx = (c + 0.2f + (float)rng.NextDouble() * 0.6f) * period / Math.Max(1, count);
            var width = 28 + rng.Next(52);
            var baseY = def.Top + 12 + rng.Next(Math.Max(1, def.Bottom - def.Top - 12));
            var puffs = 3 + width / 10;
            for (var p = 0; p < puffs; p++)
            {
                var u = puffs == 1 ? 0.5f : p / (float)(puffs - 1);
                var px = cx - width / 2f + u * width + ((float)rng.NextDouble() - 0.5f) * 4f;
                // Tallest puffs in the middle, small ones at the ends.
                var bulge = 1f - MathF.Abs(u - 0.5f) * 1.5f;
                var r = 3.5f + bulge * (4.5f + width / 8f) + (float)rng.NextDouble() * 3f;
                var py = baseY - r * 0.5f - (float)rng.NextDouble() * 3f;
                StampPuff(lit, floorOf, period, height, px, py, r, baseY);
            }
        }

        var light = Palette.Named(def.Light);
        var body = Palette.Named(def.Body);
        var shade = Palette.Named(def.Shade);
        var under = Palette.Named(def.Underside);
        var outPx = new Color[period * height];
        bool In(int x, int y) => y >= 0 && y < height && lit[y * period + PeriodicNoise.Mod(x, period)] >= 0f;
        for (var y = 0; y < height; y++)
        for (var x = 0; x < period; x++)
        {
            var i = y * period + x;
            if (lit[i] < 0f)
                continue;
            var toFloor = floorOf[i] - y;
            var v = lit[i];
            // Flat, shaded underside: the last rows over the cloud's base go grey, dithered into the body.
            if (toFloor <= 1)
                v = -0.2f;
            else if (toFloor <= 4)
                v = Math.Min(v, 0.25f + (toFloor - 2) * 0.12f);
            Color col;
            if (v < 0f || !In(x, y + 1))
                col = under;
            else if (v < 0.3f + PeriodicNoise.Bayer(x, y) * 0.15f)
                col = shade;
            else if (v > 0.72f + PeriodicNoise.Bayer(x, y) * 0.12f || !In(x - 1, y - 1))
                col = light;
            else
                col = body;
            outPx[i] = col;
        }

        return new PaintedStrip(period, height, outPx);
    }

    /// <summary>One round puff, lit from the upper left; flat at the cloud's base.</summary>
    private static void StampPuff(float[] lit, int[] floorOf, int period, int height, float cx, float cy, float r, int floorY)
    {
        for (var y = (int)MathF.Floor(cy - r); y <= (int)MathF.Ceiling(cy + r); y++)
        {
            if (y < 0 || y >= height || y > floorY)
                continue;
            for (var x = (int)MathF.Floor(cx - r); x <= (int)MathF.Ceiling(cx + r); x++)
            {
                var dx = (x + 0.5f - cx) / r;
                var dy = (y + 0.5f - cy) / r;
                var d2 = dx * dx + dy * dy;
                if (d2 > 1f)
                    continue;
                var nz = MathF.Sqrt(1f - d2);
                var v = Math.Clamp(-(dx * 0.6f + dy * 0.7f) * 0.7f + nz * 0.45f, 0f, 1f);
                var i = y * period + PeriodicNoise.Mod(x, period);
                lit[i] = v;
                floorOf[i] = floorY;
            }
        }
    }

    public static PaintedStrip Moon(MoonDef def)
    {
        var r = Math.Max(2, def.Radius);
        var size = r * 2 + 1;
        var lit = Palette.Named(def.Lit);
        var shade = Palette.Named(def.Shade);
        var crater = Palette.Named(def.Crater);
        var px = new Color[size * size];
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var dx = x - r;
            var dy = y - r;
            var d2 = dx * dx + dy * dy;
            if (d2 > r * r + r * 0.6f)
                continue;
            // Lit from the upper left like the rest of the art; the lower-right limb sits in shade.
            var limb = dx + dy > r * 0.9f;
            var col = limb ? shade : lit;
            if (!limb && PeriodicNoise.Value2(x * 7, y, 997, 3f, 3f, 11) > 0.68f)
                col = crater;
            px[y * size + x] = col;
        }

        return new PaintedStrip(size, size, px);
    }

    public readonly record struct Star(int X, int Y, Color Color, float Phase, float Rate, bool Bright);

    /// <summary>Star positions on a loop of <paramref name="period"/> pixels, between the sky top and the floor.</summary>
    public static List<Star> Stars(StarsDef def, int period, int skyHeight, int seed)
    {
        var rng = new Random(seed);
        var colors = def.Colors.Count == 0 ? new[] { Palette.White } : def.Colors.Select(Palette.Named).ToArray();
        var maxY = Math.Max(4, skyHeight - def.Floor);
        var stars = new List<Star>(def.Count);
        for (var i = 0; i < def.Count; i++)
        {
            // Denser near the top of the sky, thinning toward the glow over the horizon.
            var y = (int)(MathF.Pow((float)rng.NextDouble(), 1.6f) * maxY) + 1;
            stars.Add(new Star(
                rng.Next(period),
                y,
                colors[rng.Next(colors.Length)],
                (float)(rng.NextDouble() * MathF.Tau),
                0.6f + (float)rng.NextDouble() * 2.2f,
                rng.NextDouble() < def.Bright));
        }

        return stars;
    }
}
