using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using static OpenSandbox2D.Ui.Factory.FactoryLayout;

namespace OpenSandbox2D.Ui.Factory;

/// <summary>
/// Static pixels of the sorting-line screen: panelled wall under a hanging lamp, pipe run,
/// floor with hazard stripes, belt frame and legs. Palette colors only, dithered; baked once.
/// </summary>
public static class FactoryBackdrop
{
    public const int W = Game1.VirtualWidth;
    public const int H = Game1.VirtualHeight;
    public const int LampX = 292;
    public const int LampY = 44;

    private static readonly int[] Bayer4 =
    {
        0, 8, 2, 10,
        12, 4, 14, 6,
        3, 11, 1, 9,
        15, 7, 13, 5
    };

    public static Color[] Build()
    {
        var px = new Color[W * H];
        var b = new Canvas(px);

        Wall(b);
        Pipe(b);
        Floor(b);
        BeltFrame(b);
        Lamp(b);
        TopBar(b);
        return px;
    }

    private static void Wall(Canvas b)
    {
        var wall = Palette.Named("charcoal");
        var lit = Palette.Named("graphite");
        var seam = Palette.Named("ink");
        var seamLight = Palette.Named("slate");
        var rivet = Palette.Named("steeldark");

        for (var y = TopBarH; y < 200; y++)
        for (var x = 0; x < W; x++)
        {
            // Light cone from the lamp, dithered between two palette greys.
            var dx = Math.Abs(x - LampX) / (24f + (y - LampY) * 0.55f);
            var dy = (y - LampY) / 160f;
            var light = y > LampY ? Math.Clamp(1f - dx, 0f, 1f) * Math.Clamp(1.15f - dy, 0f, 1f) * 0.55f : 0f;
            var c = light > Threshold(x, y) ? lit : wall;
            if (StableHash.Mix((uint)x, (uint)y, 77u) % 53 == 0)
                c = lit;
            b.Set(x, y, c);
        }

        for (var x = 24; x < W; x += 48)
        {
            b.Fill(x, TopBarH, 1, 172, seam);
            b.Fill(x + 1, TopBarH, 1, 172, seamLight);
        }

        for (var x = 6; x < W; x += 8)
        {
            b.Set(x, 52, rivet);
            b.Set(x, 186, rivet);
        }

        // Dado band along the bottom of the wall.
        b.Fill(0, 188, W, 12, Palette.Named("ink"));
        b.Fill(0, 188, W, 1, Palette.Named("steeldark"));
    }

    private static void Pipe(Canvas b)
    {
        b.Fill(166, 31, W - 166, 6, Palette.Named("steeldark"));
        b.Fill(166, 32, W - 166, 1, Palette.Named("steel"));
        b.Fill(166, 36, W - 166, 1, Palette.Named("ink"));
        for (var x = 190; x < W; x += 60)
        {
            b.Fill(x, 29, 4, 10, Palette.Named("gunsmoke"));
            b.Fill(x, 29, 4, 1, Palette.Named("steelight"));
        }

        // A drop to the diverter housing.
        b.Fill(406, 37, 5, Diverter.Y - 37, Palette.Named("steeldark"));
        b.Fill(407, 37, 1, Diverter.Y - 37, Palette.Named("steel"));
    }

    private static void Floor(Canvas b)
    {
        var floor = Palette.Named("asphalt");
        var speck = Palette.Named("graphite");
        var speckLight = Palette.Named("gunsmoke");
        for (var y = 200; y < H; y++)
        for (var x = 0; x < W; x++)
        {
            var h = StableHash.Mix((uint)x, (uint)y, 9u) % 41;
            b.Set(x, y, h == 0 ? speckLight : h < 4 ? speck : floor);
        }

        b.Fill(0, 200, W, 1, Palette.Named("slate"));

        // Hazard stripes along the work area.
        var yellow = Palette.Named("signalyellow");
        var black = Palette.Named("coal");
        for (var y = 228; y < 233; y++)
        for (var x = 168; x < W; x++)
            b.Set(x, y, ((x + y) / 4) % 2 == 0 ? yellow : black);
    }

    private static void BeltFrame(Canvas b)
    {
        var face = Palette.Named("steeldark");
        var lit = Palette.Named("steel");
        var shine = Palette.Named("steelight");
        var dark = Palette.Named("ink");

        // Legs and feet.
        foreach (var x in new[] { 198, 246, 296, 346, 388 })
        {
            var top = BeltTop + BeltSurfaceH + BeltFaceH;
            b.Fill(x, top, 4, 206 - top, face);
            b.Fill(x, top, 1, 206 - top, lit);
            b.Fill(x - 2, 205, 8, 2, dark);
        }

        // Cross brace.
        b.Fill(198, 190, 194, 2, face);
        b.Fill(198, 190, 194, 1, lit);

        // Floor shadow under the belt.
        for (var x = BeltX0 - 6; x < BeltX1 + 4; x++)
        for (var y = 203; y < 208; y++)
        {
            if (Threshold(x, y) < 0.5f)
                b.Set(x, y, dark);
        }

        // Back rail, surface bed and front face.
        b.Fill(BeltX0 - 4, BeltTop - 3, BeltX1 - BeltX0 + 8, 3, lit);
        b.Fill(BeltX0 - 4, BeltTop - 3, BeltX1 - BeltX0 + 8, 1, shine);
        b.Fill(BeltX0, BeltTop, BeltX1 - BeltX0, BeltSurfaceH, Palette.Named("rubber"));
        var faceY = BeltTop + BeltSurfaceH;
        b.Fill(BeltX0 - 4, faceY, BeltX1 - BeltX0 + 8, BeltFaceH, face);
        b.Fill(BeltX0 - 4, faceY, BeltX1 - BeltX0 + 8, 1, shine);
        b.Fill(BeltX0 - 4, faceY + BeltFaceH - 1, BeltX1 - BeltX0 + 8, 1, dark);
        for (var x = BeltX0; x < BeltX1; x += 12)
            b.Set(x, faceY + 4, shine);
    }

    private static void Lamp(Canvas b)
    {
        b.Fill(LampX, TopBarH, 1, LampY - TopBarH - 6, Palette.Named("coal"));
        b.Fill(LampX - 10, LampY - 6, 21, 3, Palette.Named("seagreen"));
        b.Fill(LampX - 12, LampY - 3, 25, 3, Palette.Named("pine"));
        b.Fill(LampX - 12, LampY - 3, 25, 1, Palette.Named("jade"));
        b.Fill(LampX - 5, LampY, 11, 2, Palette.Named("lamplight"));
        b.Fill(LampX - 3, LampY + 2, 7, 1, Palette.Named("lamport"));
    }

    private static void TopBar(Canvas b)
    {
        b.Fill(0, 0, W, TopBarH, Palette.Named("soot"));
        b.Fill(0, TopBarH - 1, W, 1, Palette.Named("steeldark"));
    }

    private static float Threshold(int x, int y) => (Bayer4[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;

    private readonly struct Canvas
    {
        private readonly Color[] _px;

        public Canvas(Color[] px) => _px = px;

        public void Set(int x, int y, Color c)
        {
            if ((uint)x < W && (uint)y < H)
                _px[y * W + x] = c;
        }

        public void Fill(int x, int y, int w, int h, Color c)
        {
            for (var yy = y; yy < y + h; yy++)
            for (var xx = x; xx < x + w; xx++)
                Set(xx, yy, c);
        }
    }
}
