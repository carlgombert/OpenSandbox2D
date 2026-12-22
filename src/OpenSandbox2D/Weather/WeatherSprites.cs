using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.Weather;

/// <summary>
/// Procedural pixel-art textures for weather effects, built strictly from <see cref="Palette"/> colors:
/// organic growing puddles (clear &amp; muddy), Bayer-dithered cloud shadows, layered fog banks, and 3/4 NPC umbrellas.
/// </summary>
public sealed class WeatherSprites : IDisposable
{
    private const int CloudTileSize = 256;
    private const int FogTileW = 256;
    private const int FogTileH = 128;

    private static readonly int[,] Bayer4 =
    {
        {  0,  8,  2, 10 },
        { 12,  4, 14,  6 },
        {  3, 11,  1,  9 },
        { 15,  7, 13,  5 }
    };

    private static readonly (string Dark, string Mid, string Light, string Trim)[] UmbrellaPalettes =
    [
        ("navy", "denim", "denimlight", "silver"),
        ("oxblood", "burgundy", "maroon", "golddark"),
        ("pinedark", "slategreen", "teal", "tin"),
        ("coatdark", "coat", "coatlight", "fog"),
        ("ink", "slate", "steel", "silver"),
        ("roofshadow", "roof", "roofmid", "brassdark"),
        ("abyss", "harbor", "river", "ice")
    ];

    private readonly GraphicsDevice _device;
    private readonly Texture2D[,,] _puddles; // [shape, stage-1, muddy?1:0]
    private readonly Texture2D[] _umbrellas;
    private readonly Texture2D _cloudShadows;
    private readonly Texture2D _fogFar;
    private readonly Texture2D _fogNear;

    public WeatherSprites(GraphicsDevice device)
    {
        _device = device;
        _puddles = new Texture2D[PuddleSites.Shapes, PuddleSites.Stages, 2];
        for (var shape = 0; shape < PuddleSites.Shapes; shape++)
        for (var stage = 1; stage <= PuddleSites.Stages; stage++)
        {
            _puddles[shape, stage - 1, 0] = BakePuddle(shape, stage, muddy: false);
            _puddles[shape, stage - 1, 1] = BakePuddle(shape, stage, muddy: true);
        }

        _umbrellas = new Texture2D[UmbrellaPalettes.Length];
        for (var i = 0; i < UmbrellaPalettes.Length; i++)
            _umbrellas[i] = BakeUmbrella(UmbrellaPalettes[i]);

        _cloudShadows = BakeCloudShadowTile(CloudTileSize, seed: 4109);
        _fogFar = BakeFogTile(FogTileW, FogTileH, seed: 7211, near: false);
        _fogNear = BakeFogTile(FogTileW, FogTileH, seed: 9137, near: true);
    }

    public Texture2D CloudShadows => _cloudShadows;
    public Texture2D FogFar => _fogFar;
    public Texture2D FogNear => _fogNear;

    public Texture2D GetPuddle(int shape, int stage, bool muddy)
    {
        var sh = Math.Clamp(shape, 0, PuddleSites.Shapes - 1);
        var st = Math.Clamp(stage, 1, PuddleSites.Stages) - 1;
        return _puddles[sh, st, muddy ? 1 : 0];
    }

    public Texture2D GetUmbrella(string npcId)
    {
        var h = PuddleSites.Hash(npcId.Length, StringHash(npcId), 0x4f1bbcdc);
        return _umbrellas[(int)(h % (uint)_umbrellas.Length)];
    }

    private Texture2D BakePuddle(int shape, int stage, bool muddy)
    {
        // Flat, sleek 3/4 foreshortened puddle (aspect ~2.3:1) with crisp horizontal mirror reflection bands.
        var rx = 3 + stage * 2;
        var ry = Math.Max(2, (int)MathF.Round(rx * 0.43f));
        var w = rx * 2 + 4;
        var h = ry * 2 + 4;
        var cx = w * 0.5f;
        var cy = h * 0.5f;
        var pixels = new Color[w * h];

        var rimCol = muddy ? Palette.Named("soildark") : Palette.Named("ink");
        var edgeCol = muddy ? Palette.Named("mud") : Palette.Named("abyss");
        var bodyCol = muddy ? Palette.Named("harbor") : Palette.Named("deepwater");
        var skyCol = muddy ? Palette.Named("coolgrey") : Palette.Named("water");
        var glintCol = muddy ? Palette.Named("mist") : Palette.Named("ice");

        var lobeAngle = shape * 1.45f + 0.35f;
        var lobeAmp = 0.16f + (shape % 2) * 0.08f;
        var lobe2Angle = shape * 2.3f + 1.1f;

        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            var dx = (x + 0.5f - cx) / rx;
            var dy = (y + 0.5f - cy) / ry;
            var ang = MathF.Atan2(dy, dx);
            var warp = 1f + lobeAmp * MathF.Sin(ang * 2f + lobeAngle) + 0.09f * MathF.Cos(ang * 3f + lobe2Angle);
            var dist = MathF.Sqrt(dx * dx + dy * dy) / warp;

            if (dist > 1.12f)
                continue;

            Color c;
            if (dist > 0.94f)
            {
                // Thin damp darkening margin around the puddle edge.
                c = Premul(rimCol, muddy ? 0.28f : 0.24f);
            }
            else if (dist > 0.78f)
            {
                c = Premul(edgeCol, muddy ? 0.48f : 0.44f);
            }
            else
            {
                // Crisp horizontal mirror-reflection bands (reads as flat water, not a stone).
                var band = ((y + shape) % 3 == 0) && dx > -0.55f && dx < 0.45f;
                var topLip = dy < -0.25f && dy > -0.72f && dx < 0.30f;
                if (topLip && dist < 0.65f)
                    c = Premul(glintCol, muddy ? 0.45f : 0.68f);
                else if (band)
                    c = Premul(skyCol, muddy ? 0.48f : 0.62f);
                else
                    c = Premul(bodyCol, muddy ? 0.54f : 0.52f);
            }

            pixels[y * w + x] = c;
        }

        var tex = new Texture2D(_device, w, h);
        tex.SetData(pixels);
        return tex;
    }

    private Texture2D BakeUmbrella((string Dark, string Mid, string Light, string Trim) pal)
    {
        // 18x13 crisp 3/4 canopy dome with shaded ribs, scalloped hem, ferrule tip, and handle stub.
        const int w = 18;
        const int h = 13;
        var pixels = new Color[w * h];
        var outline = Palette.Named("ink");
        var dark = Palette.Named(pal.Dark);
        var mid = Palette.Named(pal.Mid);
        var light = Palette.Named(pal.Light);
        var trim = Palette.Named(pal.Trim);
        var handle = Palette.Named("barkmid");

        void Set(int x, int y, Color c)
        {
            if (x >= 0 && x < w && y >= 0 && y < h)
                pixels[y * w + x] = c;
        }

        // Ferrule tip on top center.
        Set(8, 0, trim);
        Set(9, 0, trim);

        // Canopy dome rows y = 1..9
        var cx = 8.5f;
        for (var y = 1; y <= 9; y++)
        {
            var ny = (y - 1f) / 8f; // 0 top .. 1 brim
            var halfW = MathF.Sqrt(Math.Max(0f, 1f - (1f - ny) * (1f - ny))) * 8.2f;
            var x0 = (int)MathF.Ceiling(cx - halfW);
            var x1 = (int)MathF.Floor(cx + halfW);

            for (var x = x0; x <= x1; x++)
            {
                // Slight scalloped arches at bottom brim row y == 9.
                if (y == 9 && (x == 3 || x == 8 || x == 9 || x == 14))
                    continue;

                var edge = x == x0 || x == x1 || y == 1 || y == 9 || (y == 8 && (x == 3 || x == 8 || x == 9 || x == 14));
                if (edge)
                {
                    Set(x, y, y == 9 || y == 8 ? dark : outline);
                    continue;
                }

                // 3/4 upper-left lighting across 3 dome ribs.
                var nx = (x - cx) / 8f;
                var onRib = MathF.Abs(nx + 0.35f) < 0.08f || MathF.Abs(nx - 0.35f) < 0.08f;
                if (onRib && y >= 3)
                    Set(x, y, dark);
                else if (nx < -0.08f && y <= 6)
                    Set(x, y, light);
                else if (nx > 0.32f || y >= 7)
                    Set(x, y, dark);
                else
                    Set(x, y, mid);
            }
        }

        // Specular droplet glint on upper-left panel.
        Set(5, 3, Palette.Named("frost"));
        Set(6, 2, light);

        // Underside shadow rim & handle grip peeking beneath the dome.
        for (var x = 4; x <= 13; x++)
            Set(x, 10, Premul(outline, 0.55f));
        Set(8, 10, handle);
        Set(8, 11, handle);
        Set(8, 12, trim);

        var tex = new Texture2D(_device, w, h);
        tex.SetData(pixels);
        return tex;
    }

    private Texture2D BakeCloudShadowTile(int size, int seed)
    {
        var pixels = new Color[size * size];
        var shadow = Palette.Named("abyss");
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            // Periodic 2-octave value noise stretched slightly along X for wind-sheared cloud decks.
            var n1 = PeriodicValue(x, y, size, size, periodX: 4, periodY: 4, seed);
            var n2 = PeriodicValue(x, y, size, size, periodX: 8, periodY: 8, seed + 131);
            var v = n1 * 0.68f + n2 * 0.32f;

            // Threshold into organic drifting cloud patches with Bayer-dithered pixel transitions.
            var density = Math.Clamp((v - 0.44f) / 0.30f, 0f, 1f);
            if (density <= 0.02f)
                continue;

            var bayer = (Bayer4[y & 3, x & 3] + 0.5f) / 16f;
            float tier;
            if (density > 0.72f)
                tier = 1f;
            else if (density > 0.40f)
                tier = density + (bayer - 0.5f) * 0.35f > 0.56f ? 0.75f : 0.42f;
            else
                tier = density > bayer * 0.42f ? 0.38f : 0f;

            if (tier > 0f)
                pixels[y * size + x] = Premul(shadow, tier);
        }

        var tex = new Texture2D(_device, size, size);
        tex.SetData(pixels);
        return tex;
    }

    private Texture2D BakeFogTile(int w, int h, int seed, bool near)
    {
        var pixels = new Color[w * h];
        var light = Palette.Named(near ? "cloud" : "mist");
        var mid = Palette.Named(near ? "mist" : "fog");

        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            // Wide horizontal mist ribbons drifting across streets and meadows.
            var n1 = PeriodicValue(x, y, w, h, periodX: 2, periodY: 4, seed);
            var n2 = PeriodicValue(x, y, w, h, periodX: 5, periodY: 8, seed + 257);
            var band = 0.5f + 0.5f * MathF.Sin((y / (float)h) * MathF.Tau * 3f + n1 * 2.4f);
            var v = n1 * 0.50f + n2 * 0.22f + band * 0.28f;

            var d = Math.Clamp((v - (near ? 0.44f : 0.36f)) / 0.38f, 0f, 1f);
            if (d <= 0.03f)
                continue;

            var bayer = (Bayer4[y & 3, x & 3] + 0.5f) / 16f;
            if (d < bayer * 0.52f)
                continue;

            var col = d > 0.62f ? light : mid;
            var alpha = d > 0.70f ? 0.76f : d > 0.40f ? 0.48f : 0.26f;
            pixels[y * w + x] = Premul(col, alpha);
        }

        var tex = new Texture2D(_device, w, h);
        tex.SetData(pixels);
        return tex;
    }

    private static float PeriodicValue(int x, int y, int w, int h, int periodX, int periodY, int seed)
    {
        var fx = x / (float)w * periodX;
        var fy = y / (float)h * periodY;
        var x0 = (int)MathF.Floor(fx);
        var y0 = (int)MathF.Floor(fy);
        var tx = Smooth(fx - x0);
        var ty = Smooth(fy - y0);
        var x1 = (x0 + 1) % periodX;
        var y1 = (y0 + 1) % periodY;
        x0 = ((x0 % periodX) + periodX) % periodX;
        y0 = ((y0 % periodY) + periodY) % periodY;

        var c00 = PuddleSites.Unit(PuddleSites.Hash(x0, y0, seed));
        var c10 = PuddleSites.Unit(PuddleSites.Hash(x1, y0, seed));
        var c01 = PuddleSites.Unit(PuddleSites.Hash(x0, y1, seed));
        var c11 = PuddleSites.Unit(PuddleSites.Hash(x1, y1, seed));
        var a = c00 + (c10 - c00) * tx;
        var b = c01 + (c11 - c01) * tx;
        return a + (b - a) * ty;
    }

    private static float Smooth(float t) => t * t * (3f - 2f * t);

    internal static Color Premul(Color c, float alpha)
    {
        var a = Math.Clamp(alpha, 0f, 1f);
        return new Color(
            (byte)MathF.Round(c.R * a),
            (byte)MathF.Round(c.G * a),
            (byte)MathF.Round(c.B * a),
            (byte)MathF.Round(255f * a));
    }

    private static int StringHash(string s)
    {
        unchecked
        {
            var h = 2166136261u;
            foreach (var ch in s)
            {
                h ^= char.ToLowerInvariant(ch);
                h *= 16777619u;
            }

            return (int)h;
        }
    }

    public void Dispose()
    {
        for (var s = 0; s < PuddleSites.Shapes; s++)
        for (var st = 0; st < PuddleSites.Stages; st++)
        {
            _puddles[s, st, 0].Dispose();
            _puddles[s, st, 1].Dispose();
        }

        foreach (var u in _umbrellas)
            u.Dispose();
        _cloudShadows.Dispose();
        _fogFar.Dispose();
        _fogNear.Dispose();
    }
}
