using OpenSandbox2D.Aquarium;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Aquarium;

/// <summary>
/// Draws an <see cref="OctopusSim"/>: back arms, the mantle sprite (pale camouflage cross-fading
/// to red as she flushes), front arms with sucker rows, blinks, her bubbles and her ink.
/// Arms are chains of tapered discs; individual discs flip from pale to red as she flushes,
/// which reads as chromatophores flickering on.
/// </summary>
public sealed class OctopusPainter
{
    // outline, back body, body, light, sucker (the mantle sprites use the same ramps)
    private static readonly string[] Pale = { "sepia", "caramel", "tan", "biscuit", "cream" };
    private static readonly string[] Red = { "oxblood", "maroon", "brickmid", "coral", "peach" };

    private readonly SpriteFactory _sprites;
    private readonly Texture2D _pixel;
    private readonly Color[] _pale;
    private readonly Color[] _red;

    public OctopusPainter(SpriteFactory sprites)
    {
        _sprites = sprites;
        _pixel = sprites.WhitePixel;
        _pale = Pale.Select(Palette.Named).ToArray();
        _red = Red.Select(Palette.Named).ToArray();
    }

    /// <summary>Ink clouds, drawn over everything in the tank so she can vanish into them.</summary>
    public void DrawInk(SpriteBatch sb, OctopusSim o, Point origin)
    {
        var dark = Palette.Named("void");
        var mid = Palette.Named("aubergine");
        foreach (var p in o.Ink)
        {
            var a = p.Alpha;
            Disc(sb, origin.X + p.X, origin.Y + p.Y, p.Radius + 1.5f, mid * (0.35f * a));
            Disc(sb, origin.X + p.X, origin.Y + p.Y, p.Radius, dark * (0.6f * a));
        }
    }

    public void Draw(SpriteBatch sb, OctopusSim o, Point origin)
    {
        var ox = origin.X;
        var oy = origin.Y;

        // shadow on the sand under her
        var lift = Math.Clamp((o.RestY - o.Y) / 50f, 0f, 1f);
        var shadowW = (int)(40 - lift * 16);
        sb.Draw(_pixel, new Rectangle(ox + (int)o.X - shadowW / 2, oy + (int)o.FloorY - 1, shadowW, 3), Palette.Named("black") * (0.28f * (1f - lift * 0.6f)));

        for (var arm = 0; arm < OctopusSim.Arms; arm += 2)
            Arm(sb, o, arm, origin, back: true);

        Mantle(sb, o, origin);

        for (var arm = 1; arm < OctopusSim.Arms; arm += 2)
            Arm(sb, o, arm, origin, back: false);

        var bubble = Palette.Named("frost");
        foreach (var b in o.Bubbles)
        {
            var x = ox + (int)b.X;
            var y = oy + (int)b.Y;
            var r = (int)MathF.Round(b.Radius);
            sb.Draw(_pixel, new Rectangle(x, y - r, 1, 1), bubble * 0.8f);
            sb.Draw(_pixel, new Rectangle(x - r, y, 1, 1), bubble * 0.6f);
            sb.Draw(_pixel, new Rectangle(x + r, y, 1, 1), bubble * 0.6f);
            sb.Draw(_pixel, new Rectangle(x, y + r, 1, 1), bubble * 0.4f);
        }
    }

    private void Mantle(SpriteBatch sb, OctopusSim o, Point origin)
    {
        var swimming = o.Pose > 0.5f;
        var paleId = swimming ? "aq_octo_swim_pale" : "aq_octo_pale";
        var redId = swimming ? "aq_octo_swim_red" : "aq_octo_red";
        if (!_sprites.TryGet(paleId, out var pale) || !_sprites.TryGet(redId, out var red))
            return;

        var fx = swimming && o.Facing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        // breathing swells the mantle a pixel; walking bobs it
        var swell = !swimming && o.Breath > 0.55f ? 1 : 0;
        var x = origin.X + (int)MathF.Round(o.X - pale.Width / 2f);
        var y = origin.Y + (int)MathF.Round(o.Y - pale.Height / 2f);
        var dest = new Rectangle(x - swell, y - swell, pale.Width + swell * 2, pale.Height + swell);
        if (o.Flush < 0.98f)
            sb.Draw(pale, dest, null, Color.White, 0f, Vector2.Zero, fx, 0f);
        if (o.Flush > 0.02f)
            sb.Draw(red, dest, null, Color.White * o.Flush, 0f, Vector2.Zero, fx, 0f);

        Eyes(sb, o, x, y, swimming, pale.Width);
    }

    private void Eyes(SpriteBatch sb, OctopusSim o, int x, int y, bool swimming, int spriteW)
    {
        var body = o.Flush > 0.5f ? _red[2] : _pale[2];
        var pupil = Palette.Named("void");
        if (swimming)
        {
            var ex = o.Facing > 0 ? 9 : spriteW - 13;
            if (o.Blinking)
                sb.Draw(_pixel, new Rectangle(x + ex, y + 8, 4, 2), body);
            return;
        }

        foreach (var ex in new[] { 9, 25 })
        {
            if (o.Blinking)
            {
                sb.Draw(_pixel, new Rectangle(x + ex - 2, y + 18, 5, 2), body);
                continue;
            }

            // the slit pupil slides a pixel toward whatever she is watching
            var gx = (int)MathF.Round(Math.Clamp(o.GazeX, -1f, 1f));
            var gy = o.GazeY < -0.6f ? -1 : 0;
            sb.Draw(_pixel, new Rectangle(x + ex - 1 + gx, y + 19 + gy, 3, 1), pupil);
        }
    }

    private void Arm(SpriteBatch sb, OctopusSim o, int arm, Point origin, bool back)
    {
        const int segs = OctopusSim.Segments;
        var flush = o.Flush;
        // walk the chain in 1 px steps so the arm is a solid, smoothly tapering tube
        var outline = new List<(float X, float Y, float R, int K)>(64);
        for (var k = 0; k < segs; k++)
        {
            var x0 = o.ArmX(arm, k);
            var y0 = o.ArmY(arm, k);
            var x1 = o.ArmX(arm, k + 1);
            var y1 = o.ArmY(arm, k + 1);
            var len = MathF.Max(1f, MathF.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0)));
            var steps = (int)MathF.Ceiling(len);
            for (var i = 0; i < steps; i++)
            {
                var t = i / (float)steps;
                var r = OctopusSim.ArmRadius(k) + (OctopusSim.ArmRadius(k + 1) - OctopusSim.ArmRadius(k)) * t;
                outline.Add((x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, r, k * 8 + i));
            }
        }

        // outline pass, body pass, then highlights and suckers
        foreach (var p in outline)
        {
            Disc(sb, origin.X + p.X, origin.Y + p.Y, p.R + 0.8f, Shade(arm, p.K, flush)[0]);
        }

        foreach (var p in outline)
        {
            var ramp = Shade(arm, p.K, flush);
            Disc(sb, origin.X + p.X, origin.Y + p.Y, p.R, back ? ramp[1] : ramp[2]);
            if (!back && p.R > 1.6f)
                sb.Draw(_pixel, new Rectangle((int)MathF.Round(origin.X + p.X - p.R * 0.4f), (int)MathF.Round(origin.Y + p.Y - p.R * 0.6f), 1, 1), ramp[3]);
        }

        if (back)
            return;
        for (var i = 3; i < outline.Count; i += 3)
        {
            var (x, y, r, k) = outline[i];
            var (px, py, _, _) = outline[i - 1];
            // suckers sit on the underside: perpendicular to the arm, on its lower side
            var dx = x - px;
            var dy = y - py;
            var nx = -dy;
            var ny = dx;
            if (ny < 0f)
            {
                nx = -nx;
                ny = -ny;
            }

            var n = MathF.Max(0.001f, MathF.Sqrt(nx * nx + ny * ny));
            var off = MathF.Max(0.6f, r * 0.7f);
            var sx = (int)MathF.Round(origin.X + x + nx / n * off);
            var sy = (int)MathF.Round(origin.Y + y + ny / n * off);
            sb.Draw(_pixel, new Rectangle(sx, sy, 1, 1), Shade(arm, k, flush)[4]);
        }
    }

    /// <summary>Pale or red ramp for one disc: discs flip to red one by one as the flush rises.</summary>
    private Color[] Shade(int arm, int k, float flush)
    {
        if (flush <= 0.02f)
            return _pale;
        if (flush >= 0.98f)
            return _red;
        // blotches a few pixels long, not single-pixel salt and pepper
        var h = (StableHash.Mix((uint)arm, (uint)(k / 5), 41u) & 1023) / 1023f;
        return h < flush ? _red : _pale;
    }

    private void Disc(SpriteBatch sb, float cx, float cy, float r, Color c)
    {
        if (r < 0.9f)
        {
            sb.Draw(_pixel, new Rectangle((int)MathF.Round(cx), (int)MathF.Round(cy), 1, 1), c);
            return;
        }

        var ri = (int)MathF.Ceiling(r);
        var x0 = (int)MathF.Round(cx);
        var y0 = (int)MathF.Round(cy);
        for (var dy = -ri; dy <= ri; dy++)
        {
            var span = r * r - dy * dy;
            if (span < 0f)
                continue;
            var half = (int)MathF.Floor(MathF.Sqrt(span));
            sb.Draw(_pixel, new Rectangle(x0 - half, y0 + dy, half * 2 + 1, 1), c);
        }
    }
}
