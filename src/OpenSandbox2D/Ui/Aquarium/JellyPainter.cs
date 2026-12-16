using OpenSandbox2D.Aquarium;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Aquarium;

/// <summary>
/// Draws drifting jellies: the bell from three pulse frames (relaxed, half, contracted) tilted
/// to the swimmer's heading and see-through, with tentacles and oral arms trailing behind it in
/// code. Crystal jellies flash green when disturbed; comb jellies have no bell pulse but eight
/// rows of beating cilia that break the light into running rainbows.
/// </summary>
public sealed class JellyPainter
{
    /// <summary>How one kind of jelly trails: thin tentacles round the rim, thicker arms from the middle.</summary>
    private sealed record Look(
        int Tentacles, float TentacleLen, string[] TentacleColors,
        int Arms, float ArmLen, string ArmColor, int ArmWidth, string? Club = null,
        bool Fringe = false, string[]? Tips = null);

    private static readonly Dictionary<string, Look> Looks = new()
    {
        ["aq_jelly_moon"] = new(0, 0f, new[] { "frost" }, 4, 0.55f, "lavender", 1, Fringe: true),
        ["aq_jelly_nettle"] = new(8, 3.0f, new[] { "maroon", "wine" }, 4, 2.2f, "cream", 2),
        ["aq_jelly_lagoon"] = new(0, 0f, new[] { "khaki" }, 8, 0.85f, "khaki", 2, Club: "periwinkle"),
        ["aq_jelly_flower"] = new(12, 0.6f, new[] { "umber", "sepia" }, 1, 0.35f, "mauve", 1,
            Tips: new[] { "neonpink", "neongreen", "signalyellow", "neoncyan" }),
        ["aq_jelly_crystal"] = new(22, 1.5f, new[] { "frost", "mist" }, 0, 0f, "frost", 1),
        ["aq_jelly_lion"] = new(30, 3.4f, new[] { "apricot", "peach", "salmon", "coral" }, 4, 1.5f, "crimson", 2),
        ["aq_comb"] = new(2, 2.6f, new[] { "frost" }, 0, 0f, "frost", 1)
    };

    private static readonly Look Default = new(6, 1.5f, new[] { "frost" }, 2, 0.8f, "lavender", 1);
    private static readonly string[] Rainbow = { "neonpink", "signalyellow", "neongreen", "neoncyan", "neonblue", "violet" };
    // share of half the sprite width the rim spans in each pulse frame (matches the art)
    private static readonly float[] RimHalf = { 0.95f, 0.78f, 0.58f };
    // dome height as a share of half the sprite width in each pulse frame
    private static readonly float[] DomeHigh = { 0.5f, 0.64f, 0.8f };

    private readonly SpriteFactory _sprites;

    public JellyPainter(SpriteFactory sprites) => _sprites = sprites;

    public void Draw(SpriteBatch sb, Swimmer s, Point origin, float alpha)
    {
        var sp = s.Species;
        var look = Looks.TryGetValue(sp.Sprite, out var l) ? l : Default;
        var comb = sp.Body == BodyKind.Comb;
        var beat = MathF.Sin(s.Phase);
        var frame = comb ? 0 : beat > 0.45f ? 2 : beat > -0.3f ? 1 : 0;
        var id = frame == 0 ? sp.Sprite : $"{sp.Sprite}_{frame}";
        if (!_sprites.TryGet(id, out var tex) && !_sprites.TryGet(sp.Sprite, out tex))
            return;

        var pixel = _sprites.WhitePixel;
        var cx = origin.X + s.X;
        var cy = origin.Y + s.Y;
        var a = s.Heading;
        var up = new Vector2(MathF.Sin(a), -MathF.Cos(a));
        var side = new Vector2(MathF.Cos(a), MathF.Sin(a));
        var halfW = tex.Width / 2f * (comb ? 0.5f : RimHalf[frame]);
        var rim = new Vector2(cx, cy) - up * (tex.Height / 2f - 1f);

        Trail(sb, pixel, s, look, rim, up, side, halfW, tex.Width, alpha);

        var bellAlpha = alpha * (comb ? 0.7f : sp.Glows ? 0.6f : 0.82f);
        sb.Draw(tex, new Vector2(MathF.Round(cx), MathF.Round(cy)), null, Color.White * bellAlpha, a,
            new Vector2(tex.Width / 2f, tex.Height / 2f), 1f, SpriteEffects.None, 0f);

        if (comb)
            CombRows(sb, pixel, s, new Vector2(cx, cy), up, side, tex.Width, tex.Height, alpha);
        if (s.Glow > 0f)
            GlowRing(sb, pixel, s, rim, up, side, halfW, tex.Width / 2f * DomeHigh[frame], alpha);
    }

    /// <summary>Tentacles round the rim and oral arms from the middle, streaming away from the bell
    /// and lagging behind its motion, with a slow wave running down them.</summary>
    private static void Trail(SpriteBatch sb, Texture2D pixel, Swimmer s, Look look, Vector2 rim, Vector2 up, Vector2 side,
        float halfW, int width, float alpha)
    {
        var down = -up;
        var drag = new Vector2(-s.Vx, -s.Vy) * 0.05f;
        var t = s.Phase;

        for (var j = 0; j < look.Arms; j++)
        {
            var u = look.Arms == 1 ? 0f : -0.3f + 0.6f * j / (look.Arms - 1);
            var start = rim + side * (u * halfW);
            var n = Math.Max(3, (int)(look.ArmLen * width));
            var c = Palette.Named(look.ArmColor);
            for (var k = 0; k < n; k++)
            {
                var f = k / (float)n;
                var wave = MathF.Sin(t * 0.7f + j * 1.9f - k * 0.22f) * (1f + f * 2.2f);
                var p = start + down * k + side * (wave + u * k * 0.25f) + drag * k * 0.4f;
                var fade = alpha * (0.75f - f * 0.45f);
                Dot(sb, pixel, p, c * fade);
                if (look.ArmWidth > 1)
                    Dot(sb, pixel, p + side * (MathF.Sin(k * 1.3f + j) > 0.2f ? 1f : -1f), c * (fade * 0.6f));   // frills
                if (look.Club is { } club && k == n - 1)
                {
                    var cc = Palette.Named(club) * (alpha * 0.8f);
                    Dot(sb, pixel, p + down, cc);
                    Dot(sb, pixel, p + down + side, cc);
                    Dot(sb, pixel, p + down * 2f, cc);
                }
            }
        }

        for (var j = 0; j < look.Tentacles; j++)
        {
            var u = look.Tentacles == 1 ? 0f : -0.95f + 1.9f * j / (look.Tentacles - 1);
            var start = rim + side * (u * halfW);
            var n = Math.Max(2, (int)(look.TentacleLen * width * (0.75f + 0.25f * MathF.Sin(j * 2.3f))));
            var c = Palette.Named(look.TentacleColors[j % look.TentacleColors.Length]);
            for (var k = 0; k < n; k++)
            {
                var f = k / (float)n;
                var wave = MathF.Sin(t * 0.9f + j * 1.3f - k * 0.3f) * f * 3f;
                var p = start + down * k + side * (wave + u * k * 0.12f) + drag * k;
                Dot(sb, pixel, p, c * (alpha * (0.6f - f * 0.45f)));
            }

            if (look.Tips is { } tips)
                Dot(sb, pixel, start + down * n + side * MathF.Sin(t * 0.9f + j * 1.3f - n * 0.3f) * 3f,
                    Palette.Named(tips[j % tips.Length]) * alpha);
        }

        if (!look.Fringe)
            return;
        // a fine fringe of short tentacles all round the rim
        var fringe = Palette.Named("frost");
        for (var x = -halfW; x <= halfW; x += 1.5f)
        {
            var len = 2f + MathF.Abs(MathF.Sin(x * 1.7f)) * 1.5f;
            for (var k = 1; k <= len; k++)
                Dot(sb, pixel, rim + side * x + up * 0.5f - up * k + drag * k, fringe * (alpha * 0.35f));
        }
    }

    /// <summary>Eight rows of cilia (four on this side) shimmering in waves that run down the body.</summary>
    private static void CombRows(SpriteBatch sb, Texture2D pixel, Swimmer s, Vector2 c, Vector2 up, Vector2 side,
        int w, int h, float alpha)
    {
        var ry = h / 2f - 1.5f;
        var rx = w / 2f - 1f;
        var clock = s.Phase * 1.4f;
        for (var row = 0; row < 4; row++)
        {
            var u = -0.75f + row * 0.5f;
            for (var k = 1; k < h - 2; k++)
            {
                var yy = -ry + k;                              // from the top of the body down
                var across = MathF.Sqrt(MathF.Max(0f, 1f - yy * yy / (ry * ry))) * rx * u;
                var p = c + side * across - up * yy;
                var hue = (int)MathF.Floor(clock * 2f - k * 0.5f + row * 1.5f);
                var shine = 0.5f + 0.5f * MathF.Sin(clock * 3f - k * 0.8f + row);
                var col = Palette.Named(Rainbow[((hue % Rainbow.Length) + Rainbow.Length) % Rainbow.Length]);
                Dot(sb, pixel, p, col * (alpha * (0.2f + 0.75f * shine * shine)));
            }
        }
    }

    /// <summary>Crystal jellies light up green round the rim and along their canals when disturbed.</summary>
    private static void GlowRing(SpriteBatch sb, Texture2D pixel, Swimmer s, Vector2 rim, Vector2 up, Vector2 side,
        float halfW, float dome, float alpha)
    {
        var k = Math.Clamp(s.Glow / 1.2f, 0f, 1f) * alpha;
        var green = Palette.Named("neongreen");
        var bright = Palette.Named("fluorescent");
        for (var i = 0; i <= 24; i++)
        {
            var th = MathF.PI * i / 24f;
            var p = rim + side * (MathF.Cos(th) * (halfW + 1f)) + up * (MathF.Sin(th) * (dome + 1f));
            Dot(sb, pixel, p, green * (k * 0.6f));
            Dot(sb, pixel, rim + side * (MathF.Cos(th) * (halfW + 2.5f)) + up * (MathF.Sin(th) * (dome + 2.5f)), green * (k * 0.22f));
        }

        // the glowing spots round the margin and a wash up the canals
        for (var x = -halfW; x <= halfW; x += 1.5f)
        {
            Dot(sb, pixel, rim + side * x, bright * k);
            Dot(sb, pixel, rim + side * x * 0.85f + up * (dome * 0.35f), green * (k * 0.45f));
            Dot(sb, pixel, rim + side * x * 0.6f + up * (dome * 0.7f), green * (k * 0.3f));
        }
    }

    private static void Dot(SpriteBatch sb, Texture2D pixel, Vector2 p, Color c) =>
        sb.Draw(pixel, new Rectangle((int)MathF.Round(p.X), (int)MathF.Round(p.Y), 1, 1), c);
}
