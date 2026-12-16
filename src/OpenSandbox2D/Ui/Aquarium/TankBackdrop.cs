using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Ui.Aquarium;

/// <summary>
/// Baked pixels of the watch screen, one pair per tank scene: the water behind everything
/// (gradient, far ridges, floor) and the gallery in front of it (dark wall, glass frame, rail,
/// reflections) with a see-through hole for the glass. Palette colours only, Bayer-dithered.
/// </summary>
public static class TankBackdrop
{
    private static readonly int[] Bayer4 =
    {
        0, 8, 2, 10,
        12, 4, 14, 6,
        3, 11, 1, 9,
        15, 7, 13, 5
    };

    // ------------------------------------------------------------------ water

    /// <summary>The water and floor, glass-sized.</summary>
    public static Color[] Water(TankScene scene)
    {
        var g = AquariumLayout.Glass(scene);
        var w = g.Width;
        var h = g.Height;
        var px = new Color[w * h];
        var ramp = Ramp(WaterRamp(scene));
        var sand = AquariumLayout.SandH(scene);

        if (scene == TankScene.Jelly)
        {
            JellyWater(px, w, h);
            return px;
        }

        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            var v = y / (float)(h - sand);
            var side = MathF.Abs(x - w / 2f) / (w / 2f);
            var shade = v * 0.92f + side * side * 0.28f;
            // slow bands of brighter water near the top, as if lit through the surface
            shade -= MathF.Max(0f, 0.25f - v) * (0.5f + 0.5f * MathF.Sin(x * 0.045f + MathF.Sin(x * 0.013f) * 3f)) * 0.6f;
            if (scene == TankScene.River)
                shade += TrunkShade(x, y, w, h, h - sand);
            px[y * w + x] = Pick(ramp, shade, x, y);
        }

        switch (scene)
        {
            case TankScene.OpenOcean:
                Ridges(px, w, h, sand, Ramp("deepwater", "navy", "abyss", "night"), 0.5f, 11u);
                Floor(px, w, h, sand, Ramp("abyss", "night", "storm", "slateblue", "denimmid"), 0.6f, 3u, pebbles: false);
                break;
            case TankScene.Reef:
                Ridges(px, w, h, sand + 4, Ramp("teal", "lagoon", "seagreen", "harbor"), 0.42f, 5u);
                Floor(px, w, h, sand, Ramp("drygrass", "khaki", "canvas", "dust", "sand", "sawdust"), 0.5f, 9u, pebbles: true);
                break;
            case TankScene.Sand:
                SandBed(px, w, h, sand);
                break;
            case TankScene.River:
                Floor(px, w, h, sand, Ramp("peat", "umber", "sienna", "cinnamon", "sepia", "toast"), 0.5f, 13u, pebbles: true);
                break;
            default:
                BackRocks(px, w, h, sand);
                Floor(px, w, h, sand, Ramp("peat", "mud", "soillight", "burlap", "canvas", "biscuit"), 0.4f, 21u, pebbles: true);
                break;
        }

        return px;
    }

    /// <summary>The jellyfish theater: deep blue water lit from a spot high in the middle.</summary>
    private static void JellyWater(Color[] px, int w, int h)
    {
        var ramp = Ramp("denimmid", "denimdark", "navy", "abyss", "void");
        var cx = w / 2f;
        var cy = h * 0.3f;
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            var dx = (x - cx) / (w * 0.55f);
            var dy = (y - cy) / (h * 0.8f);
            var d = MathF.Sqrt(dx * dx + dy * dy);
            // faint folds of light hanging down, like a curtain behind the jellies
            var folds = MathF.Max(0f, MathF.Sin(x * 0.06f + MathF.Sin(y * 0.02f) * 1.5f)) * 0.08f * (1f - y / (float)h);
            px[y * w + x] = Pick(ramp, 0.1f + d * 0.85f + y / (float)h * 0.2f - folds, x, y);
        }
    }

    /// <summary>A deep, pale bed of sand seen from just above: lighter far back, faint ripples.</summary>
    private static void SandBed(Color[] px, int w, int h, int sand)
    {
        var ramp = Ramp("tan", "biscuit", "sand", "sawdust", "cream");
        var top = h - sand;
        for (var x = 0; x < w; x++)
        {
            var y0 = top + (int)((Noise1(x * 0.012f, 41u) - 0.5f) * 8f);
            for (var y = Math.Max(0, y0); y < h; y++)
            {
                var depth = (y - y0) / (float)Math.Max(1, h - y0);
                var ripple = MathF.Sin(x * 0.12f + MathF.Pow(depth, 0.7f) * 38f + Noise1(x * 0.02f, 42u) * 4f) > 0.75f ? 0.18f : 0f;
                var v = 0.2f + depth * 0.45f + ripple - (y == y0 ? 0.2f : 0f) + (Noise2(x * 0.3f, y * 0.3f) - 0.5f) * 0.12f;
                px[y * w + x] = Pick(ramp, 1f - v, x, y);
            }
        }

        // shell grit and the odd darker pebble
        for (var i = 0; i < w / 4; i++)
        {
            var hx = (int)(StableHash.Mix((uint)i, 43u, 1u) % (uint)w);
            var hy = top + 4 + (int)(StableHash.Mix((uint)i, 43u, 2u) % (uint)Math.Max(1, sand - 6));
            if (hy < h)
                px[hy * w + hx] = Palette.Named(i % 3 == 0 ? "ivory" : i % 3 == 1 ? "tan" : "khaki");
        }
    }

    private static readonly (float X, float Width, float Dark)[] RiverTrunks =
    {
        (0.08f, 16f, 0.16f), (0.27f, 9f, 0.09f), (0.44f, 22f, 0.2f), (0.63f, 11f, 0.1f), (0.86f, 18f, 0.14f)
    };

    /// <summary>Flooded forest: how much darker the water is where a far tree trunk stands in it.</summary>
    private static float TrunkShade(int x, int y, int w, int h, int floor)
    {
        var dark = 0f;
        foreach (var (tx, tw, k) in RiverTrunks)
        {
            var cx = tx * w + MathF.Sin(y * 0.03f + tx * 9f) * 3f;
            var half = tw / 2f + MathF.Max(0f, y - floor + 30) * 0.25f;   // flares at the root
            var d = MathF.Abs(x - cx) / half;
            if (d <= 1f)
                dark = MathF.Max(dark, k * (1f - d * d * 0.5f));
        }

        return dark;
    }

    private static string[] WaterRamp(TankScene scene) => scene switch
    {
        TankScene.OpenOcean => new[] { "waterlight", "skymid", "water", "skydeep", "deepwater", "navy", "abyss" },
        TankScene.Reef => new[] { "windowlight", "turquoise", "teal", "lagoon", "seagreen", "harbor" },
        TankScene.Sand => new[] { "frost", "windowlight", "sky", "skymid", "water", "skydeep" },
        TankScene.River => new[] { "honey", "ochre", "toast", "sepia", "umber", "peat" },
        _ => new[] { "seafoam", "verdigris", "seagreen", "pine", "pinedark" }
    };

    /// <summary>Far ridges or rock walls on the horizon, a shade apart from the water.</summary>
    private static void Ridges(Color[] px, int w, int h, int floorH, Color[] ramp, float height, uint seed)
    {
        var baseY = h - floorH;
        for (var x = 0; x < w; x++)
        {
            var n = Noise1(x * 0.018f, seed) * 0.6f + Noise1(x * 0.06f, seed + 7) * 0.25f + Noise1(x * 0.17f, seed + 3) * 0.15f;
            var top = baseY - (int)(n * h * height * 0.55f) - 6;
            for (var y = Math.Max(0, top); y < baseY; y++)
            {
                var depth = (y - top) / (float)Math.Max(1, baseY - top);
                px[y * w + x] = Pick(ramp, 0.15f + depth * 0.9f, x, y);
            }
        }
    }

    /// <summary>Octopus tank: stacked boulders across the back, dark in the cracks.</summary>
    private static void BackRocks(Color[] px, int w, int h, int sand)
    {
        var ramp = Ramp("pinedark", "trashbag", "slategreen", "oxidized", "lichen");
        var rocks = new (float X, float Y, float Rx, float Ry)[]
        {
            (0.06f, 0.62f, 0.16f, 0.3f), (0.3f, 0.72f, 0.2f, 0.22f), (0.52f, 0.66f, 0.14f, 0.26f),
            (0.95f, 0.58f, 0.18f, 0.34f), (0.74f, 0.74f, 0.16f, 0.2f), (0.16f, 0.82f, 0.14f, 0.14f)
        };
        var floor = h - sand;
        for (var y = 0; y < floor; y++)
        for (var x = 0; x < w; x++)
        {
            foreach (var r in rocks)
            {
                var dx = (x / (float)w - r.X) / r.Rx;
                var dy = (y / (float)h - r.Y) / r.Ry;
                var d = dx * dx + dy * dy;
                if (d > 1f)
                    continue;
                // lit from above-left, darker toward the edges
                var lightness = 0.2f + (1f - d) * 0.35f - dy * 0.25f - dx * 0.12f + (Noise2(x * 0.2f, y * 0.2f) - 0.5f) * 0.3f;
                px[y * w + x] = Pick(ramp, 1f - lightness - 0.25f, x, y);
                break;
            }
        }
    }

    private static void Floor(Color[] px, int w, int h, int sand, Color[] ramp, float bumps, uint seed, bool pebbles)
    {
        var top = h - sand;
        for (var x = 0; x < w; x++)
        {
            var lift = (int)((Noise1(x * 0.05f, seed) - 0.5f) * sand * bumps);
            var y0 = Math.Max(0, top + lift);
            for (var y = y0; y < h; y++)
            {
                var depth = (y - y0) / (float)Math.Max(1, h - y0);
                // the crest catches light; ripples further down
                var ripple = MathF.Sin(x * 0.21f + y * 0.9f + Noise1(x * 0.03f, seed + 1) * 6f) * 0.12f;
                var v = 0.25f + depth * 0.55f + ripple - (y == y0 ? 0.35f : 0f);
                px[y * w + x] = Pick(ramp, 1f - v, x, y);
            }
        }

        if (!pebbles)
            return;
        var dark = ramp[0];
        var light = ramp[^1];
        for (var i = 0; i < w / 3; i++)
        {
            var hx = (int)(StableHash.Mix((uint)i, seed, 1u) % (uint)w);
            var hy = top + 3 + (int)(StableHash.Mix((uint)i, seed, 2u) % (uint)Math.Max(1, sand - 4));
            if (hy >= h)
                continue;
            px[hy * w + hx] = i % 3 == 0 ? light : dark;
            if (i % 4 == 0 && hx + 1 < w)
                px[hy * w + hx + 1] = dark;
        }
    }

    // ------------------------------------------------------------------ gallery

    /// <summary>The viewing gallery around the glass, full screen. The glass area is transparent
    /// except for faint reflections, so it can be drawn over the animals.</summary>
    public static Color[] Gallery(TankScene scene)
    {
        const int w = AquariumLayout.W;
        const int h = AquariumLayout.H;
        var px = new Color[w * h];
        var g = AquariumLayout.Glass(scene);
        var wall = scene switch
        {
            TankScene.Jelly => Ramp("void", "black", "night", "coatdark", "navy", "indigo"),
            TankScene.River => Ramp("void", "black", "peat", "trunkshadow", "umber", "sepia"),
            _ => Ramp("void", "black", "night", "coatdark", "denimdark", "navy")
        };

        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            // light spilling out of the tank onto the wall
            float d;
            if (scene == TankScene.Jelly)
            {
                var ex = (x - (g.X + g.Width / 2f)) / (g.Width / 2f);
                var ey = (y - (g.Y + g.Height / 2f)) / (g.Height / 2f);
                d = MathF.Max(0f, MathF.Sqrt(ex * ex + ey * ey) - 1f) * g.Height / 2f;
            }
            else
            {
                var dx = Math.Max(0, Math.Max(g.X - x, x - g.Right));
                var dy = Math.Max(0, Math.Max(g.Y - y, y - g.Bottom));
                d = MathF.Sqrt(dx * dx + dy * dy);
            }

            var spill = MathF.Exp(-d / 34f);
            var floorGlow = y > g.Bottom ? MathF.Max(0f, 1f - (y - g.Bottom) / 30f) * 0.25f : 0f;
            px[y * w + x] = Pick(wall, 0.92f - spill * 0.62f - floorGlow, x, y);
        }

        switch (scene)
        {
            case TankScene.OpenOcean:
                Window(px, g, radius: 6, Ramp("coal", "soot", "gunmetal", "steeldark", "steel"));
                Rail(px, g);
                break;
            case TankScene.Reef:
                Arch(px, g);
                Rail(px, g);
                break;
            case TankScene.Jelly:
                Oval(px, g);
                break;
            case TankScene.Sand:
                WhiteFrame(px, g);
                break;
            case TankScene.River:
                WoodFrame(px, g);
                break;
            default:
                Cylinder(px, g);
                break;
        }

        Reflections(px, g, scene);
        Bars(px);
        return px;
    }

    /// <summary>Thick acrylic window: rounded frame, bevel, bolts. Clears the glass.</summary>
    private static void Window(Color[] px, Rectangle g, int radius, Color[] metal)
    {
        const int t = 6;
        var outer = new Rectangle(g.X - t, g.Y - t, g.Width + t * 2, g.Height + t * 2);
        for (var y = outer.Y; y < outer.Bottom; y++)
        for (var x = outer.X; x < outer.Right; x++)
        {
            if (!InRounded(outer, x, y, radius + t))
                continue;
            var inGlass = InRounded(g, x, y, radius);
            if (inGlass)
            {
                Set(px, x, y, Color.Transparent);
                continue;
            }

            // bevel: light on the top/left of the frame, dark on the bottom/right
            var fromOuter = Math.Min(Math.Min(x - outer.X, outer.Right - 1 - x), Math.Min(y - outer.Y, outer.Bottom - 1 - y));
            var lit = y - outer.Y < t && fromOuter < t ? 0.15f : y > g.Bottom ? 0.55f : 0.35f;
            var v = fromOuter == 0 ? 1f : fromOuter == t - 1 || fromOuter == t ? 0.9f : 0.75f - lit;
            Set(px, x, y, Pick(metal, v, x, y));
        }

        // bolts around the frame
        for (var x = outer.X + 10; x < outer.Right - 6; x += 24)
        {
            Bolt(px, x, outer.Y + 2);
            Bolt(px, x, outer.Bottom - 4);
        }

        for (var y = outer.Y + 14; y < outer.Bottom - 10; y += 24)
        {
            Bolt(px, outer.X + 2, y);
            Bolt(px, outer.Right - 4, y);
        }
    }

    /// <summary>The jellyfish theater: a heavy oval ring of dark steel with brass bolts. Clears the oval.</summary>
    private static void Oval(Color[] px, Rectangle g)
    {
        var ring = Ramp("coal", "soot", "graphite", "gunmetal", "steeldark", "steel", "steelight");
        const float t = 8f;
        var cx = g.X + g.Width / 2f;
        var cy = g.Y + g.Height / 2f;
        var rx = g.Width / 2f;
        var ry = g.Height / 2f;
        for (var y = (int)(g.Y - t - 1); y < g.Bottom + t + 1; y++)
        for (var x = (int)(g.X - t - 1); x < g.Right + t + 1; x++)
        {
            var nx = (x + 0.5f - cx) / rx;
            var ny = (y + 0.5f - cy) / ry;
            var n = MathF.Sqrt(nx * nx + ny * ny);
            var out_ = (n - 1f) * MathF.Min(rx, ry) * (1f + MathF.Abs(nx) * 0.35f);   // px outside the glass, roughly
            if (out_ <= 0f)
            {
                Set(px, x, y, Color.Transparent);
                continue;
            }

            if (out_ > t)
                continue;
            // a rolled ring: lit along its top, a bright lip at the glass, dark outer edge
            var across = out_ / t;
            var lit = -ny * 0.25f - nx * 0.1f;
            var v = across < 0.18f ? 0.92f : across > 0.85f ? 0.05f : 0.55f + lit - MathF.Abs(across - 0.5f) * 0.3f;
            Set(px, x, y, Pick(ring, v, x, y));
        }

        for (var i = 0; i < 28; i++)
        {
            var a = i / 28f * MathF.PI * 2f;
            var bx = (int)MathF.Round(cx + MathF.Cos(a) * (rx + t * 0.62f));
            var by = (int)MathF.Round(cy + MathF.Sin(a) * (ry + t * 0.55f));
            Set(px, bx, by, Palette.Named("gold"));
            Set(px, bx + 1, by, Palette.Named("brass"));
            Set(px, bx, by + 1, Palette.Named("brassdark"));
        }
    }

    /// <summary>The garden eel tank: a slim ivory frame on a white cabinet, very plain.</summary>
    private static void WhiteFrame(Color[] px, Rectangle g)
    {
        var ivory = Ramp("putty", "stucco", "bone", "ivory", "white");
        const int t = 5;
        var outer = new Rectangle(g.X - t, g.Y - t, g.Width + t * 2, g.Height + t * 2);
        for (var y = outer.Y; y < AquariumLayout.BottomBarY; y++)
        for (var x = outer.X - 4; x < outer.Right + 4; x++)
        {
            if (InRounded(g, x, y, 3))
            {
                Set(px, x, y, Color.Transparent);
                continue;
            }

            if (y < outer.Bottom && InRounded(outer, x, y, 5))
            {
                var fromOuter = Math.Min(Math.Min(x - outer.X, outer.Right - 1 - x), Math.Min(y - outer.Y, outer.Bottom - 1 - y));
                var v = fromOuter == 0 ? 0.35f : fromOuter >= t - 1 ? 0.45f : y < g.Y ? 0.95f : 0.8f;
                Set(px, x, y, Pick(ivory, v, x, y));
            }
            else if (y >= outer.Bottom + 2)
            {
                // the cabinet: a pale box with a shadowed recess under its top
                var v = y < outer.Bottom + 4 ? 0.9f : y < outer.Bottom + 6 ? 0.2f : 0.62f - (y - outer.Bottom) * 0.004f;
                if (x == outer.X - 4 || x == outer.Right + 3)
                    v = 0.3f;
                Set(px, x, y, Pick(ivory, v, x, y));
            }
        }
    }

    /// <summary>The electric eel's tank: a dark wooden frame and cabinet, a wire for the bulbs and
    /// the housing of the voltmeter (needle, bulbs and digits are drawn live on top).</summary>
    private static void WoodFrame(Color[] px, Rectangle g)
    {
        var wood = Ramp("soot", "trunkshadow", "bark", "barkmid", "wood", "woodmid");
        const int t = 7;
        var outer = new Rectangle(g.X - t, g.Y - t, g.Width + t * 2, g.Height + t * 2);
        for (var y = outer.Y; y < AquariumLayout.BottomBarY; y++)
        for (var x = outer.X - 3; x < outer.Right + 3; x++)
        {
            if (g.Contains(x, y))
            {
                Set(px, x, y, Color.Transparent);
                continue;
            }

            float v;
            if (y < outer.Bottom && x >= outer.X && x < outer.Right)
            {
                var fromOuter = Math.Min(Math.Min(x - outer.X, outer.Right - 1 - x), Math.Min(y - outer.Y, outer.Bottom - 1 - y));
                var grain = MathF.Sin((y < g.Y || y >= g.Bottom ? x : y) * 0.7f + Noise1((y < g.Y || y >= g.Bottom ? y : x) * 0.4f, 7u) * 5f) * 0.08f;
                v = fromOuter == 0 ? 0.08f : fromOuter == t - 1 ? 0.15f : (y < g.Y ? 0.72f : 0.52f) + grain;
            }
            else if (y >= outer.Bottom)
            {
                v = y == outer.Bottom ? 0.9f : 0.4f + MathF.Sin(x * 0.35f) * 0.05f;
                if (x == outer.X - 3 || x == outer.Right + 2)
                    v = 0.1f;
            }
            else
            {
                continue;
            }

            Set(px, x, y, Pick(wood, v, x, y));
        }

        // posts for the bulb wire
        var (wireY, x0, x1) = AquariumLayout.BulbWire;
        foreach (var postX in new[] { x0, x1 })
        for (var y = wireY - 2; y < g.Y - t; y++)
        {
            Set(px, postX, y, Palette.Named("barkmid"));
            Set(px, postX + 1, y, Palette.Named("trunkshadow"));
        }

        // voltmeter housing: a steel case with a cream dial and a dark readout window
        var m = AquariumLayout.Voltmeter;
        var steel = Ramp("coal", "graphite", "gunmetal", "steeldark", "steel", "steelight");
        for (var y = m.Y; y < m.Bottom; y++)
        for (var x = m.X; x < m.Right; x++)
        {
            var edge = x == m.X || y == m.Y ? 0.95f : x == m.Right - 1 || y == m.Bottom - 1 ? 0.05f : 0.45f;
            Set(px, x, y, Pick(steel, edge, x, y));
        }

        var dial = new Rectangle(m.X + 5, m.Y + 14, m.Width - 10, 40);
        for (var y = dial.Y; y < dial.Bottom; y++)
        for (var x = dial.X; x < dial.Right; x++)
            Set(px, x, y, Palette.Named(y == dial.Y || x == dial.X ? "biscuit" : "cream"));
        var pivot = new Vector2(dial.Center.X, dial.Bottom - 5);
        for (var i = 0; i <= 10; i++)
        {
            var a = MathF.PI * (1f - i / 10f);
            var len = i % 5 == 0 ? 6 : 3;
            for (var k = 0; k < len; k++)
            {
                var r = 28 - k;
                var c = i >= 8 ? "signalred" : "coal";
                Set(px, (int)MathF.Round(pivot.X + MathF.Cos(a) * r), (int)MathF.Round(pivot.Y - MathF.Sin(a) * r), Palette.Named(c));
            }
        }

        var readout = new Rectangle(m.X + 8, dial.Bottom + 6, m.Width - 16, 16);
        for (var y = readout.Y; y < readout.Bottom; y++)
        for (var x = readout.X; x < readout.Right; x++)
            Set(px, x, y, Palette.Named(y == readout.Y || x == readout.X ? "coal" : "void"));
    }

    /// <summary>Stone arch with a keystone around the reef window.</summary>
    private static void Arch(Color[] px, Rectangle g)
    {
        var stone = Ramp("black", "storm", "slateblue", "denimmid", "coatlight", "periwinkle");
        const int t = 8;
        var r = g.Width / 2;
        var archH = 46;
        bool InArch(Rectangle rc, int x, int y, int grow)
        {
            if (x < rc.X - grow || x >= rc.Right + grow || y >= rc.Bottom + grow)
                return false;
            var top = rc.Y + archH;
            if (y >= top)
                return y >= rc.Y - grow;
            // elliptical crown
            var dx = (x - (rc.X + rc.Width / 2f)) / (r + grow);
            var dy = (y - top) / (float)(archH + grow);
            return dx * dx + dy * dy <= 1f;
        }

        for (var y = g.Y - t - 2; y < g.Bottom + t; y++)
        for (var x = g.X - t; x < g.Right + t; x++)
        {
            if (InArch(g, x, y, 0))
            {
                Set(px, x, y, Color.Transparent);
                continue;
            }

            if (!InArch(g, x, y, t))
                continue;
            var edge = !InArch(g, x, y, t - 1) || InArch(g, x, y, 1);
            // voussoir joints radiating from the crown, courses on the jambs
            var cx = g.X + g.Width / 2f;
            var ang = MathF.Atan2(y - (g.Y + archH), x - cx);
            var joint = y < g.Y + archH ? MathF.Abs(MathF.Sin(ang * 9f)) < 0.07f : (y - g.Y) % 12 == 0;
            var v = edge ? 0.95f : joint ? 0.85f : 0.45f + (y - g.Y) / (float)g.Height * 0.25f;
            Set(px, x, y, Pick(stone, v, x, y));
        }

        // keystone
        var kx = g.X + g.Width / 2;
        for (var y = g.Y - t - 2; y < g.Y + 3; y++)
        {
            var half = 5 + (y - (g.Y - t - 2)) / 3;
            for (var x = kx - half; x <= kx + half; x++)
            {
                if (InArch(g, x, y, 0))
                    continue;
                var v = x == kx - half || x == kx + half || y == g.Y - t - 2 ? 0.95f : 0.3f;
                Set(px, x, y, Pick(stone, v, x, y));
            }
        }
    }

    /// <summary>The octopus's tank: a glass cylinder under a steel lid on a wooden plinth, in a spotlight.</summary>
    private static void Cylinder(Color[] px, Rectangle g)
    {
        // spotlight cone on the back wall
        var wallLit = Ramp("night", "coatdark", "dusk", "storm");
        var cx = g.X + g.Width / 2f;
        for (var y = AquariumLayout.TopBarH; y < g.Y; y++)
        for (var x = g.X - 30; x < g.Right + 30; x++)
        {
            var spread = 20f + (y - AquariumLayout.TopBarH) * 3.2f;
            var k = 1f - MathF.Abs(x - cx) / spread;
            if (k > 0f)
                Set(px, x, y, Pick(wallLit, 0.85f - k * 0.4f, x, y));
        }

        for (var y = g.Y; y < g.Bottom; y++)
        for (var x = g.X; x < g.Right; x++)
            Set(px, x, y, Color.Transparent);

        // glass edges: curvature shading and bright vertical highlights
        for (var y = g.Y; y < g.Bottom; y++)
        {
            for (var i = 0; i < 5; i++)
            {
                var a = (5 - i) * 0.09f;
                Set(px, g.X + i, y, Palette.Named("black") * a);
                Set(px, g.Right - 1 - i, y, Palette.Named("black") * a);
            }

            Set(px, g.X + 9, y, Palette.Named("ice") * 0.42f);
            Set(px, g.X + 10, y, Palette.Named("ice") * 0.22f);
            Set(px, g.X + 14, y, Palette.Named("ice") * 0.12f);
            Set(px, g.Right - 12, y, Palette.Named("ice") * 0.16f);
        }

        // lid: a steel band with a rolled rim
        var steel = Ramp("irondark", "steeldark", "steel", "tinlight", "chrome");
        for (var y = g.Y - 10; y < g.Y; y++)
        for (var x = g.X - 6; x < g.Right + 6; x++)
        {
            var v = y == g.Y - 10 ? 0.1f : y == g.Y - 1 ? 0.95f : 0.35f + (y - (g.Y - 10)) * 0.05f;
            var sheen = MathF.Abs(x - (g.X + g.Width * 0.3f)) < 10f ? -0.25f : 0f;
            Set(px, x, y, Pick(steel, v + sheen, x, y));
        }

        Set(px, g.X - 6, g.Y - 10, Color.Transparent);
        Set(px, g.Right + 5, g.Y - 10, Color.Transparent);
        // a pipe up to the ceiling: the tank's filter line
        for (var y = AquariumLayout.TopBarH; y < g.Y - 10; y++)
        {
            Set(px, g.Right - 40, y, Palette.Named("steeldark"));
            Set(px, g.Right - 39, y, Palette.Named("steel"));
            Set(px, g.Right - 38, y, Palette.Named("irondark"));
        }

        // plinth: dark wood with a brass band
        var wood = Ramp("trunkshadow", "bark", "barkmid", "woodmid", "woodlight");
        var top = g.Bottom;
        var bottom = AquariumLayout.BottomBarY;
        for (var y = top; y < bottom; y++)
        for (var x = g.X - 10; x < g.Right + 10; x++)
        {
            var v = y < top + 3 ? (y == top ? 0.05f : 0.3f) : y > bottom - 3 ? 0.9f : 0.55f + MathF.Sin(x * 0.5f + y * 0.05f) * 0.08f;
            if (x == g.X - 10 || x == g.Right + 9)
                v = 0.95f;
            Set(px, x, y, Pick(wood, v, x, y));
        }

        for (var x = g.X - 9; x < g.Right + 9; x++)
        {
            Set(px, x, top + 5, Palette.Named("brass"));
            Set(px, x, top + 6, Palette.Named("brassdark"));
        }

        // brass name plate
        var plate = AquariumLayout.NamePlate(TankScene.Den);
        for (var y = plate.Y; y < plate.Bottom; y++)
        for (var x = plate.X; x < plate.Right; x++)
        {
            var edge = y == plate.Y || x == plate.X ? "gold" : y == plate.Bottom - 1 || x == plate.Right - 1 ? "brassdark" : "brass";
            Set(px, x, y, Palette.Named(edge));
        }
    }

    /// <summary>A brass handrail on posts along the bottom of the window.</summary>
    private static void Rail(Color[] px, Rectangle g)
    {
        var railY = g.Bottom + 3;
        for (var x = 0; x < AquariumLayout.W; x++)
        {
            Set(px, x, railY, Palette.Named("honey"));
            Set(px, x, railY + 1, Palette.Named("brass"));
            Set(px, x, railY + 2, Palette.Named("brassdark"));
        }

        for (var x = 40; x < AquariumLayout.W; x += 100)
        for (var y = railY + 3; y < AquariumLayout.BottomBarY; y++)
        {
            Set(px, x, y, Palette.Named("brass"));
            Set(px, x + 1, y, Palette.Named("brassdark"));
        }
    }

    /// <summary>Faint diagonal glare on the glass.</summary>
    private static void Reflections(Color[] px, Rectangle g, TankScene scene)
    {
        var glare = Palette.Named("white");
        var streaks = scene is TankScene.Den or TankScene.River
            ? new[] { (0.62f, 10f, 0.05f) }
            : new[] { (0.18f, 16f, 0.05f), (0.24f, 4f, 0.07f), (0.71f, 26f, 0.035f) };
        foreach (var (at, width, alpha) in streaks)
        {
            var x0 = g.X + g.Width * at;
            for (var y = g.Y; y < g.Bottom; y++)
            {
                var sx = x0 - (y - g.Y) * 0.55f;
                for (var x = (int)sx; x < sx + width; x++)
                {
                    if (x < g.X || x >= g.Right)
                        continue;
                    var i = y * AquariumLayout.W + x;
                    if (px[i].A == 0 && Bayer(x, y) < 0.75f)
                        px[i] = glare * alpha;
                }
            }
        }
    }

    private static void Bars(Color[] px)
    {
        for (var y = 0; y < AquariumLayout.TopBarH; y++)
        for (var x = 0; x < AquariumLayout.W; x++)
            Set(px, x, y, Palette.Named(y == AquariumLayout.TopBarH - 1 ? "steeldark" : "soot"));
        for (var y = AquariumLayout.BottomBarY; y < AquariumLayout.H; y++)
        for (var x = 0; x < AquariumLayout.W; x++)
            Set(px, x, y, Palette.Named(y == AquariumLayout.BottomBarY ? "steeldark" : "soot"));
    }

    private static void Bolt(Color[] px, int x, int y)
    {
        Set(px, x, y, Palette.Named("steelight"));
        Set(px, x + 1, y, Palette.Named("steel"));
        Set(px, x, y + 1, Palette.Named("steel"));
        Set(px, x + 1, y + 1, Palette.Named("irondark"));
    }

    // ------------------------------------------------------------------ helpers

    private static bool InRounded(Rectangle r, int x, int y, int radius)
    {
        if (x < r.X || x >= r.Right || y < r.Y || y >= r.Bottom)
            return false;
        var cx = Math.Clamp(x, r.X + radius, r.Right - 1 - radius);
        var cy = Math.Clamp(y, r.Y + radius, r.Bottom - 1 - radius);
        var dx = x - cx;
        var dy = y - cy;
        return dx * dx + dy * dy <= radius * radius;
    }

    private static void Set(Color[] px, int x, int y, Color c)
    {
        if ((uint)x < AquariumLayout.W && (uint)y < AquariumLayout.H)
            px[y * AquariumLayout.W + x] = c;
    }

    private static Color[] Ramp(params string[] names) => names.Select(Palette.Named).ToArray();

    /// <summary>Ordered-dither pick: <paramref name="v"/> 0 is the first colour, 1 the last.</summary>
    private static Color Pick(Color[] ramp, float v, int x, int y)
    {
        var f = Math.Clamp(v, 0f, 1f) * (ramp.Length - 1);
        var i = (int)f;
        if (i < ramp.Length - 1 && f - i > Bayer(x, y))
            i++;
        return ramp[i];
    }

    private static float Bayer(int x, int y) => (Bayer4[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;

    private static float Noise1(float x, uint seed)
    {
        var i = (int)MathF.Floor(x);
        var f = x - i;
        var a = StableHash.Mix((uint)i, seed) / (float)uint.MaxValue;
        var b = StableHash.Mix((uint)(i + 1), seed) / (float)uint.MaxValue;
        var t = f * f * (3f - 2f * f);
        return a + (b - a) * t;
    }

    private static float Noise2(float x, float y)
    {
        var ix = (int)MathF.Floor(x);
        var iy = (int)MathF.Floor(y);
        var fx = x - ix;
        var fy = y - iy;
        float H(int a, int b) => StableHash.Mix((uint)a, (uint)b, 17u) / (float)uint.MaxValue;
        var tx = fx * fx * (3f - 2f * fx);
        var ty = fy * fy * (3f - 2f * fy);
        var top = H(ix, iy) + (H(ix + 1, iy) - H(ix, iy)) * tx;
        var bot = H(ix, iy + 1) + (H(ix + 1, iy + 1) - H(ix, iy + 1)) * tx;
        return top + (bot - top) * ty;
    }
}
