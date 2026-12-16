using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Ui.Casino;

/// <summary>
/// Static pixels of the slot machine close-up: dark wallpaper, the cabinet with chrome trim,
/// marquee box, reel bezel and curved reel faces, LED readout, belly glass, coin tray, lever
/// mount and the control deck. Palette colors only; built once. Animated parts (bulbs, reels,
/// lever, coins) are drawn on top by <see cref="SlotScreen"/>.
/// </summary>
public static class SlotCabinetBackdrop
{
    public const int W = Game1.VirtualWidth;
    public const int H = Game1.VirtualHeight;

    // Cabinet.
    public const int CabinetLeft = 128;
    public const int CabinetRight = 352;
    public static readonly Rectangle Marquee = new(138, 4, 204, 38);

    // Reels: three faces, three visible rows each.
    public const int ReelW = 40;
    public const int RowH = 28;
    public const int WindowTop = 54;
    public const int WindowBottom = WindowTop + RowH * 3;
    public static readonly int[] ReelX = { 176, 220, 264 };
    public static readonly Rectangle Bezel = new(166, 46, 148, 100);

    public static readonly Rectangle Led = new(168, 151, 144, 22);
    public static readonly Rectangle Belly = new(146, 177, 188, 26);
    public static readonly Rectangle Tray = new(180, 207, 120, 22);
    public const int TrayFloor = 224;

    // Lever mount on the cabinet's right side.
    public static readonly Rectangle LeverMount = new(352, 104, 12, 22);
    public const int LeverX = 358;

    public const int DeckTop = 238;

    private static readonly int[] Bayer4 =
    {
        0, 8, 2, 10,
        12, 4, 14, 6,
        3, 11, 1, 9,
        15, 7, 13, 5
    };

    /// <summary>Row centre y of row -1, 0, +1.</summary>
    public static int RowCenter(int row) => WindowTop + RowH * (row + 1) + RowH / 2;

    public static int ReelCenter(int reel) => ReelX[reel] + ReelW / 2;

    public static Color[] Build()
    {
        var px = new Color[W * H];
        Wall(px);
        Cabinet(px);
        MarqueeBox(px);
        ReelBezel(px);
        LedPanel(px);
        BellyGlass(px);
        CoinTray(px);
        Lever(px);
        Deck(px);
        return px;
    }

    private static void Wall(Color[] px)
    {
        var dark = Palette.Named("void");
        var mid = Palette.Named("aubergine");
        var lattice = Palette.Named("wine");
        var stud = Palette.Named("golddark");
        for (var y = 0; y < H; y++)
        for (var x = 0; x < W; x++)
        {
            // Diamond damask lattice, fading toward the edges.
            var u = (x + 8) % 24;
            var v = (y + 4) % 24;
            var onLattice = u == v || u == 23 - v;
            var dx = (x - W / 2f) / 260f;
            var dy = (y - 110f) / 190f;
            var e = Math.Clamp(1.2f - MathF.Sqrt(dx * dx + dy * dy), 0f, 1f);
            var threshold = (Bayer4[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;
            var c = e * 0.55f > threshold ? mid : dark;
            if (onLattice && e > threshold * 0.9f)
                c = lattice;
            if (u == 0 && v == 0 && e > 0.3f)
                c = stud;
            Set(px, x, y, c);
        }
    }

    private static void Cabinet(Color[] px)
    {
        var body = Palette.Named("crimson");
        var bodyDark = Palette.Named("wine");
        var bodyDeep = Palette.Named("oxblood");
        var chrome = Palette.Named("chrome");
        var chromeHi = Palette.Named("steelight");
        var chromeLo = Palette.Named("steel");
        var shadow = Palette.Named("void");

        // Drop shadow on the wall.
        Fill(px, CabinetRight, 8, 5, DeckTop - 8, Palette.Black);
        for (var y = 0; y < DeckTop; y++)
        for (var x = CabinetLeft; x < CabinetRight; x++)
        {
            // Cylindrical shading across the cabinet front.
            var t = (x - CabinetLeft) / (float)(CabinetRight - CabinetLeft);
            var threshold = (Bayer4[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;
            var c = body;
            if (t < 0.06f || t > 0.94f)
                c = bodyDeep;
            else if (t < 0.14f)
                c = (t - 0.06f) / 0.08f > threshold ? body : bodyDark;
            else if (t > 0.8f)
                c = (0.94f - t) / 0.14f > threshold ? body : bodyDark;
            Set(px, x, y, c);
        }

        // Chrome side pillars.
        foreach (var x0 in new[] { CabinetLeft, CabinetRight - 6 })
        {
            Fill(px, x0, 0, 6, DeckTop, chromeLo);
            Fill(px, x0 + 1, 0, 2, DeckTop, chrome);
            Fill(px, x0 + 1, 0, 1, DeckTop, chromeHi);
            Fill(px, x0 + 5, 0, 1, DeckTop, shadow);
        }

        // Horizontal trim strips between sections.
        foreach (var y in new[] { 44, 148, 175, 205 })
        {
            Fill(px, CabinetLeft + 6, y, CabinetRight - CabinetLeft - 12, 1, chromeHi);
            Fill(px, CabinetLeft + 6, y + 1, CabinetRight - CabinetLeft - 12, 1, chromeLo);
        }
    }

    private static void MarqueeBox(Color[] px)
    {
        var r = Marquee;
        var frame = Palette.Named("golddark");
        var frameHi = Palette.Named("gold");
        RoundedFill(px, r, Palette.Named("brassdark"));
        var inner = new Rectangle(r.X + 3, r.Y + 3, r.Width - 6, r.Height - 6);
        RoundedFill(px, inner, Palette.Named("void"));
        // Sunburst behind the title.
        var cx = inner.Center.X;
        var cy = inner.Bottom + 10f;
        for (var y = inner.Y; y < inner.Bottom; y++)
        for (var x = inner.X; x < inner.Right; x++)
        {
            if (!Inside(inner, x, y, 3))
                continue;
            var a = MathF.Atan2(y - cy, x - cx);
            var ray = (int)MathF.Floor((a + MathF.PI) / (MathF.PI / 18f));
            if (ray % 2 == 0)
                Set(px, x, y, Palette.Named("oxblood"));
            else
                Set(px, x, y, Palette.Named("wine"));
        }

        Outline(px, r, frame, 4);
        Fill(px, r.X + 4, r.Y, r.Width - 8, 1, frameHi);
    }

    private static void ReelBezel(Color[] px)
    {
        var b = Bezel;
        var chrome = Palette.Named("chrome");
        var hi = Palette.Named("steelight");
        var lo = Palette.Named("steel");
        var dark = Palette.Named("steeldark");
        RoundedFill(px, b, lo);
        var face = new Rectangle(b.X + 2, b.Y + 2, b.Width - 4, b.Height - 4);
        RoundedFill(px, face, chrome);
        Fill(px, b.X + 3, b.Y + 1, b.Width - 6, 1, hi);
        Fill(px, b.X + 3, b.Bottom - 2, b.Width - 6, 1, dark);

        // Recessed window.
        var win = new Rectangle(ReelX[0] - 4, WindowTop - 3, ReelX[2] + ReelW - ReelX[0] + 8, WindowBottom - WindowTop + 6);
        Fill(px, win.X, win.Y, win.Width, win.Height, Palette.Named("void"));
        Fill(px, win.X, win.Bottom, win.Width, 1, hi);

        // Reel faces: bright in the middle, darker toward the top and bottom (the drum curves away).
        var ramp = new[]
        {
            Palette.Named("white"), Palette.Named("ivory"), Palette.Named("bone"),
            Palette.Named("linen"), Palette.Named("biscuit")
        };
        foreach (var x0 in ReelX)
        {
            for (var y = WindowTop; y < WindowBottom; y++)
            for (var x = x0; x < x0 + ReelW; x++)
            {
                var v = MathF.Abs((y + 0.5f - (WindowTop + WindowBottom) / 2f) / ((WindowBottom - WindowTop) / 2f));
                var h = MathF.Abs((x + 0.5f - (x0 + ReelW / 2f)) / (ReelW / 2f));
                var level = v * v * 3.2f + MathF.Max(0f, h - 0.8f) * 6f;
                var threshold = (Bayer4[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;
                var i = Math.Min((int)level, ramp.Length - 1);
                var frac = level - (int)level;
                var c = frac > threshold && i < ramp.Length - 1 ? ramp[i + 1] : ramp[i];
                Set(px, x, y, c);
            }
        }
    }

    private static void LedPanel(Color[] px)
    {
        var r = Led;
        Fill(px, r.X, r.Y, r.Width, r.Height, Palette.Named("steeldark"));
        Fill(px, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2, Palette.Named("void"));
        // Cell dividers for Lines | Bet | Win.
        foreach (var x in new[] { r.X + 44, r.X + 92 })
            Fill(px, x, r.Y + 1, 1, r.Height - 2, Palette.Named("steeldark"));
        // Faint unlit LED grid.
        for (var y = r.Y + 2; y < r.Bottom - 2; y += 2)
        for (var x = r.X + 2; x < r.Right - 2; x += 2)
            Set(px, x, y, Palette.Named("coal"));
    }

    private static void BellyGlass(Color[] px)
    {
        var r = Belly;
        RoundedFill(px, r, Palette.Named("golddark"));
        var inner = new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4);
        Fill(px, inner.X, inner.Y, inner.Width, inner.Height, Palette.Named("void"));
        // Rays fanning out from both ends, leaving the middle calm for the message text.
        foreach (var (ox, dir) in new[] { (inner.X, 1), (inner.Right - 1, -1) })
        {
            for (var y = inner.Y; y < inner.Bottom; y++)
            for (var dx = 0; dx < 44; dx++)
            {
                var x = ox + dx * dir;
                var a = MathF.Atan2(y - inner.Center.Y, dx + 1f);
                var ray = (int)MathF.Floor((a + MathF.PI) / (MathF.PI / 10f));
                var threshold = (Bayer4[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;
                if (ray % 2 == 0 && 1f - dx / 44f > threshold)
                    Set(px, x, y, Palette.Named("oxblood"));
            }
        }
    }

    private static void CoinTray(Color[] px)
    {
        var r = Tray;
        RoundedFill(px, r, Palette.Named("steel"));
        Fill(px, r.X + 2, r.Y, r.Width - 4, 1, Palette.Named("steelight"));
        var mouth = new Rectangle(r.X + 4, r.Y + 3, r.Width - 8, r.Height - 6);
        for (var y = mouth.Y; y < mouth.Bottom; y++)
        {
            var t = (y - mouth.Y) / (float)mouth.Height;
            var c = t < 0.35f ? Palette.Named("void") : t < 0.75f ? Palette.Named("coal") : Palette.Named("graphite");
            Fill(px, mouth.X, y, mouth.Width, 1, c);
        }

        Fill(px, mouth.X, mouth.Bottom, mouth.Width, 1, Palette.Named("steelight"));
        Fill(px, r.X + 1, r.Bottom - 1, r.Width - 2, 1, Palette.Named("steeldark"));
    }

    private static void Lever(Color[] px)
    {
        var r = LeverMount;
        Fill(px, r.X, r.Y, r.Width, r.Height, Palette.Named("steel"));
        Fill(px, r.X, r.Y, r.Width, 1, Palette.Named("steelight"));
        Fill(px, r.X + 1, r.Y + 1, 2, r.Height - 2, Palette.Named("chrome"));
        Fill(px, r.Right - 1, r.Y + 1, 1, r.Height - 1, Palette.Named("steeldark"));
        Fill(px, r.X, r.Bottom - 1, r.Width, 1, Palette.Named("steeldark"));
        // Slot the arm runs in.
        Fill(px, LeverX - 1, r.Y + 3, 3, r.Height - 6, Palette.Named("void"));
    }

    private static void Deck(Color[] px)
    {
        var top = Palette.Named("steelight");
        var lip = Palette.Named("chrome");
        var face = Palette.Named("steeldark");
        var faceLo = Palette.Named("gunmetal");
        var grain = Palette.Named("graphite");
        for (var x = 0; x < W; x++)
        {
            Set(px, x, DeckTop - 2, Palette.Black);
            Set(px, x, DeckTop - 1, top);
            Set(px, x, DeckTop, lip);
            Set(px, x, DeckTop + 1, Palette.Named("steel"));
            for (var y = DeckTop + 2; y < H; y++)
            {
                var c = y < DeckTop + 5 ? faceLo : face;
                if (StableHash.Mix((uint)(x / 7), (uint)y, 11u) % 9 == 0)
                    c = grain;
                Set(px, x, y, c);
            }
        }
    }

    // ---------------- Helpers ----------------

    private static bool Inside(Rectangle r, int x, int y, int radius)
    {
        if (!r.Contains(x, y))
            return false;
        var cx = x < r.X + radius ? r.X + radius : x >= r.Right - radius ? r.Right - radius - 1 : x;
        var cy = y < r.Y + radius ? r.Y + radius : y >= r.Bottom - radius ? r.Bottom - radius - 1 : y;
        var dx = x - cx;
        var dy = y - cy;
        return dx * dx + dy * dy <= radius * radius;
    }

    private static void RoundedFill(Color[] px, Rectangle r, Color c, int radius = 3)
    {
        for (var y = r.Y; y < r.Bottom; y++)
        for (var x = r.X; x < r.Right; x++)
        {
            if (Inside(r, x, y, radius))
                Set(px, x, y, c);
        }
    }

    private static void Outline(Color[] px, Rectangle r, Color c, int radius)
    {
        for (var y = r.Y; y < r.Bottom; y++)
        for (var x = r.X; x < r.Right; x++)
        {
            if (Inside(r, x, y, radius) && !Inside(new Rectangle(r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2), x, y, radius - 1))
                Set(px, x, y, c);
        }
    }

    private static void Fill(Color[] px, int x0, int y0, int w, int h, Color c)
    {
        for (var y = y0; y < y0 + h; y++)
        for (var x = x0; x < x0 + w; x++)
            Set(px, x, y, c);
    }

    private static void Set(Color[] px, int x, int y, Color c)
    {
        if (x < 0 || y < 0 || x >= W || y >= H)
            return;
        px[y * W + x] = c;
    }
}
