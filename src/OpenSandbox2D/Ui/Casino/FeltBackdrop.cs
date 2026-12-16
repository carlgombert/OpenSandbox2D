using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Ui.Casino;

/// <summary>
/// Full-screen casino table close-up: dithered felt with a vignette, padded leather rail and
/// wood edge along the bottom. Palette colors only; built once per table kind.
/// </summary>
public static class FeltBackdrop
{
    public const int W = Game1.VirtualWidth;
    public const int H = Game1.VirtualHeight;

    private static readonly int[] Bayer4 =
    {
        0, 8, 2, 10,
        12, 4, 14, 6,
        3, 11, 1, 9,
        15, 7, 13, 5
    };

    /// <summary>Top y of the leather rail at column <paramref name="x"/>.</summary>
    public static int RailTop(int x)
    {
        var t = (x - W / 2f) / (W / 2f);
        return 236 + (int)MathF.Round(12f * t * t);
    }

    public const int RailThickness = 10;

    public static Color[] Build(bool blackjack)
    {
        var px = new Color[W * H];
        var ramp = new[]
        {
            Palette.Named("emerald"),
            Palette.Named("seagreen"),
            Palette.Named("pine"),
            Palette.Named("pinedark")
        };
        var speck = Palette.Named("jade");

        for (var y = 0; y < H; y++)
        {
            for (var x = 0; x < W; x++)
            {
                var dx = (x - W / 2f) / 270f;
                var dy = (y - 120f) / 175f;
                var e = MathF.Sqrt(dx * dx + dy * dy);
                var level = Math.Clamp((e - 0.5f) / 0.55f, 0f, 1f) * (ramp.Length - 1);
                var baseLevel = Math.Min((int)level, ramp.Length - 2);
                var frac = level - baseLevel;
                var threshold = (Bayer4[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;
                var c = frac > threshold ? ramp[baseLevel + 1] : ramp[baseLevel];
                if (baseLevel == 0 && frac < 0.3f && StableHash.Mix((uint)x, (uint)y, 31u) % 37 == 0)
                    c = speck;
                px[y * W + x] = c;
            }
        }

        if (blackjack)
            DecorateBlackjack(px);

        DrawRail(px);
        return px;
    }

    private static void DrawRail(Color[] px)
    {
        var feltShadow = Palette.Named("pinedark");
        var top = Palette.Named("burgundy");
        var leather = Palette.Named("maroon");
        var leatherDark = Palette.Named("oxblood");
        var stitch = Palette.Named("wine");
        var underside = Palette.Named("void");
        var wood = Palette.Named("bark");
        var woodGrain = Palette.Named("barkmid");
        var woodEdge = Palette.Named("woodmid");

        for (var x = 0; x < W; x++)
        {
            var rail = RailTop(x);
            Set(px, x, rail - 1, feltShadow);
            if ((x & 1) == 0)
                Set(px, x, rail - 2, feltShadow);

            for (var y = rail; y < H; y++)
            {
                var d = y - rail;
                Color c;
                if (d == 0)
                    c = top;
                else if (d < 4)
                    c = d == 2 && x % 4 == 0 ? stitch : leather;
                else if (d < RailThickness - 1)
                    c = leatherDark;
                else if (d == RailThickness - 1)
                    c = underside;
                else if (d == RailThickness)
                    c = woodEdge;
                else
                    c = StableHash.Mix((uint)(x / 9), (uint)y, 7u) % 5 == 0 ? woodGrain : wood;
                Set(px, x, y, c);
            }
        }
    }

    private static void DecorateBlackjack(Color[] px)
    {
        var line = Palette.Named("golddark");
        var ring = Palette.Named("gold");

        // Printed arcs that frame "Blackjack pays 3 to 2".
        DrawArc(px, 240f, -40f, 215f, 128f, 28, 452, line);
        DrawArc(px, 240f, -40f, 222f, 172f, 22, 458, line);

        // Betting spot in front of the player.
        DrawEllipse(px, 240f, 207f, 24f, 12f, ring);
        DrawEllipse(px, 240f, 207f, 21f, 10f, line);
    }

    /// <summary>Lower half of an ellipse, 1px, gap-free.</summary>
    private static void DrawArc(Color[] px, float cx, float cy, float rx, float ry, int x0, int x1, Color c)
    {
        var prev = -1;
        for (var x = x0; x <= x1; x++)
        {
            var t = (x + 0.5f - cx) / rx;
            if (t * t > 1f)
            {
                prev = -1;
                continue;
            }

            var y = (int)MathF.Round(cy + ry * MathF.Sqrt(1f - t * t));
            if (prev >= 0)
            {
                var a = Math.Min(prev, y);
                var b = Math.Max(prev, y);
                for (var yy = a + 1; yy < b; yy++)
                    Set(px, yy < (a + b) / 2 ? x - 1 : x, yy, c);
            }

            Set(px, x, y, c);
            prev = y;
        }
    }

    private static void DrawEllipse(Color[] px, float cx, float cy, float rx, float ry, Color c)
    {
        var steps = (int)(MathF.Tau * MathF.Max(rx, ry) * 2f);
        for (var i = 0; i < steps; i++)
        {
            var a = i / (float)steps * MathF.Tau;
            var x = (int)MathF.Round(cx + MathF.Cos(a) * rx - 0.5f);
            var y = (int)MathF.Round(cy + MathF.Sin(a) * ry - 0.5f);
            Set(px, x, y, c);
        }
    }

    private static void Set(Color[] px, int x, int y, Color c)
    {
        if (x < 0 || y < 0 || x >= W || y >= H)
            return;
        px[y * W + x] = c;
    }
}
