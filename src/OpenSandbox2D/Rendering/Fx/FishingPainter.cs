using OpenSandbox2D.Fishing;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Rendering.Fx;

/// <summary>Where the angler stands: feet in ground pixels and the unit cast direction on the ground.</summary>
public readonly record struct FishingRig(float FeetX, float FeetY, float DirX, float DirY)
{
    public const float HandHeight = 9f;
    public const float RodLength = 21f;

    public float HandX => FeetX + 4f;

    /// <summary>Unit vector to the angler's rod-hand side on the ground (screen right when facing south).</summary>
    public float SideX => DirY;
    public float SideY => -DirX;

    /// <summary>
    /// Rod tip as ground point plus height for a pitch in degrees. The rod leans out to the rod-hand side so
    /// it never foreshortens to a dot when pointing straight down the screen.
    /// </summary>
    public (float X, float Y, float H) Tip(float pitchDeg)
    {
        var a = pitchDeg * MathF.PI / 180f;
        var reach = MathF.Cos(a) * RodLength;
        var side = 3f + MathF.Abs(reach) * 0.55f + MathF.Max(0f, MathF.Sin(a)) * 3f;
        var fwd = reach * 0.75f;
        return (HandX + DirX * fwd + SideX * side, FeetY + DirY * fwd + SideY * side,
            HandHeight + MathF.Sin(a) * RodLength);
    }

    /// <summary>Where the bobber floats for a cast of <paramref name="tiles"/>.</summary>
    public (float X, float Y) Landing(float tiles)
    {
        var d = tiles * 16f + 8f;
        return (HandX + DirX * d + SideX * 10f, FeetY + DirY * d + SideY * 10f);
    }
}

/// <summary>
/// Draws fishing at native pixels with palette colors: rod, line, bobber, rings and spray in the world;
/// the power bar, bite alert, catch meter and the held-up catch over it (unlit).
/// </summary>
public sealed class FishingPainter
{
    private const int TrackH = 112;
    private const int PanelW = 30;
    private const int PanelH = TrackH + 12;

    private static readonly string[] FishGlyph =
    {
        "...bbb...",
        ".bbsssb.t",
        "bsssessbt",
        ".bllllbtt",
        "...bbb..t",
    };

    private readonly SpriteFactory _sprites;
    private float _camX;
    private float _camY;

    public FishingPainter(SpriteFactory sprites) => _sprites = sprites;

    private Texture2D Px => _sprites.WhitePixel;

    private static Color C(string name) => Palette.Named(name);

    private int Sx(float x) => PixelSnap.ToScreen(x, _camX);
    private int Sy(float y) => PixelSnap.ToScreen(y, _camY);

    private void Pixel(SpriteBatch sb, int x, int y, Color c) => sb.Draw(Px, new Rectangle(x, y, 1, 1), c);

    private void Rect(SpriteBatch sb, int x, int y, int w, int h, Color c) =>
        sb.Draw(Px, new Rectangle(x, y, w, h), c);

    /// <summary>Screen position of the bobber (waterline point) and its height above the water.</summary>
    public static (float X, float Y, float H) Bobber(FishingSession s, FishingFx fx, in FishingRig rig, float flight)
    {
        var tip = rig.Tip(fx.RodPitch);
        switch (s.Phase)
        {
            case FishingPhase.Casting:
            {
                var t = Math.Clamp(s.PhaseTime / Math.Max(0.05f, flight), 0f, 1f);
                var (lx, ly) = rig.Landing(s.CastDistance);
                var h = tip.H * (1f - t) + 26f * MathF.Sin(MathF.PI * t);
                return (tip.X + (lx - tip.X) * t, tip.Y + (ly - tip.Y) * t, h);
            }
            case FishingPhase.Waiting:
            case FishingPhase.Bite:
            case FishingPhase.Reeling:
            {
                var (lx, ly) = rig.Landing(s.CastDistance);
                if (s.Phase == FishingPhase.Reeling)
                {
                    // the hooked fish tugs the float around
                    lx += MathF.Sin(fx.Time * 7.3f) * 3f;
                    ly += MathF.Sin(fx.Time * 4.1f) * 1.5f;
                }

                return (lx, ly, 0f);
            }
            default:
                return (tip.X, tip.Y, Math.Max(0f, tip.H - 6f));
        }
    }

    // ------------------------------------------------------------------ world layer

    public void DrawWorld(SpriteBatch sb, FishingSession s, FishingFx fx, in FishingRig rig, float flight,
        float camX, float camY)
    {
        _camX = camX;
        _camY = camY;

        foreach (var r in fx.Rings)
            DrawRing(sb, r);

        var bob = Bobber(s, fx, rig, flight);
        var showLine = !(s.Phase == FishingPhase.Result && s.Outcome != FishingOutcome.ReeledIn) || s.PhaseTime < 0.12f;
        var tip = rig.Tip(fx.RodPitch);
        var tx = Sx(tip.X);
        var ty = Sy(tip.Y - tip.H);
        var bx = Sx(bob.X);
        var by = Sy(bob.Y - bob.H);

        if (showLine)
        {
            var sag = s.Phase switch
            {
                FishingPhase.Waiting => 8f,
                FishingPhase.Bite => 2f,
                FishingPhase.Reeling => MathF.Sin(fx.Time * 50f) * 0.8f,
                _ => 0.5f
            };
            Curve(sb, tx, ty, bx, by, sag, C("silver") * 0.85f, 1);
        }

        DrawRod(sb, s, fx, rig, tx, ty, bx, by);

        if (showLine)
            DrawBobber(sb, s, fx, bx, by, bob.H > 0.5f);

        foreach (var d in fx.Drops)
        {
            var c = d.Age < 0.15f ? C("foam") : C("waterlight");
            Pixel(sb, Sx(d.X), Sy(d.Y - d.Z), c);
        }
    }

    private void DrawRod(SpriteBatch sb, FishingSession s, FishingFx fx, in FishingRig rig, int tx, int ty, int bx, int by)
    {
        var hx = Sx(rig.HandX);
        var hy = Sy(rig.FeetY - FishingRig.HandHeight);
        // bend the blank toward the line while a fish pulls
        var bend = s.Phase switch
        {
            FishingPhase.Reeling => 4f,
            FishingPhase.Bite => 2.5f,
            _ => 0f
        };
        var dx = bx - tx;
        var dy = by - ty;
        var len = MathF.Max(1f, MathF.Sqrt(dx * dx + dy * dy));
        var cx = (hx + tx) * 0.5f + dx / len * bend;
        var cy = (hy + ty) * 0.5f + dy / len * bend;

        var n = (int)MathF.Max(MathF.Abs(tx - hx), MathF.Abs(ty - hy)) * 2 + 2;
        for (var i = 0; i <= n; i++)
        {
            var t = i / (float)n;
            var u = 1f - t;
            var x = (int)MathF.Round(u * u * hx + 2f * u * t * cx + t * t * tx);
            var y = (int)MathF.Round(u * u * hy + 2f * u * t * cy + t * t * ty);
            // cork grip, dark lacquered blank with thread wraps, painted tip
            var c = t < 0.2f ? C("toast")
                : t > 0.93f ? C("signalred")
                : (i % 7 == 3 && t < 0.85f) ? C("brass")
                : C("graphite");
            Pixel(sb, x, y, c);
            if (t < 0.2f)
                Pixel(sb, x + 1, y, C("sepia"));
            else if (t < 0.55f)
                Pixel(sb, x + 1, y, C("soot"));
        }

        // reel seat
        var rx = (int)MathF.Round(hx + (tx - hx) * 0.18f);
        var ry = (int)MathF.Round(hy + (ty - hy) * 0.18f);
        Rect(sb, rx - 1, ry, 2, 2, C("steel"));
        Pixel(sb, rx - 1, ry, C("chrome"));
    }

    private void DrawBobber(SpriteBatch sb, FishingSession s, FishingFx fx, int bx, int by, bool airborne)
    {
        var ink = C("ink");
        if (airborne)
        {
            Rect(sb, bx - 2, by - 4, 5, 6, ink);
            Rect(sb, bx - 1, by - 3, 3, 2, C("signalred"));
            Rect(sb, bx - 1, by - 1, 3, 2, C("bone"));
            Pixel(sb, bx - 1, by - 3, C("coral"));
            return;
        }

        switch (s.Phase)
        {
            case FishingPhase.Reeling:
            {
                // float dragged under: a foam wake
                var j = (int)MathF.Round(MathF.Sin(fx.Time * 20f));
                for (var k = 1; k <= 3; k++)
                {
                    Pixel(sb, bx - k + j, by + k / 2, C("foam"));
                    Pixel(sb, bx + k + j, by + k / 2, C("foam"));
                }

                Pixel(sb, bx + j, by - 1, C("signalred"));
                return;
            }
            case FishingPhase.Bite:
                Rect(sb, bx - 2, by - 1, 5, 2, ink);
                Rect(sb, bx - 1, by - 1, 3, 1, C("signalred"));
                Rect(sb, bx - 3, by + 1, 7, 1, C("foam"));
                return;
        }

        var bobY = (int)MathF.Round(MathF.Sin(fx.Time * 3.1f) * 0.6f);
        if (s.SinceNibble < 0.22f)
            bobY += 1;
        var y = by + bobY;
        Rect(sb, bx - 2, y - 5, 5, 6, ink);
        Rect(sb, bx - 1, y - 4, 3, 2, C("signalred"));
        Pixel(sb, bx - 1, y - 4, C("coral"));
        Rect(sb, bx - 1, y - 2, 3, 2, C("bone"));
        Pixel(sb, bx, y - 6, ink);
        // waterline glint
        Pixel(sb, bx - 3, by + 1, C("foam") * 0.8f);
        Pixel(sb, bx + 3, by + 1, C("foam") * 0.8f);
    }

    private void DrawRing(SpriteBatch sb, in FishingFx.Ring r)
    {
        var t = Math.Clamp(r.Age / r.Life, 0f, 1f);
        var ease = 1f - (1f - t) * (1f - t);
        var rx = 1.5f + r.Size * 11f * ease;
        var ry = rx * 0.42f;
        var c = C("foam") * ((1f - t) * 0.75f);
        var cx = Sx(r.X);
        var cy = Sy(r.Y);
        var steps = Math.Max(8, (int)(rx * 3f));
        for (var i = 0; i < steps; i++)
        {
            // skip the back arc segments now and then so it shimmers
            if (i % 5 == 0 && t > 0.3f)
                continue;
            var a = i / (float)steps * MathF.PI * 2f;
            Pixel(sb, cx + (int)MathF.Round(MathF.Cos(a) * rx), cy + (int)MathF.Round(MathF.Sin(a) * ry), c);
        }
    }

    private void Curve(SpriteBatch sb, int x0, int y0, int x1, int y1, float sag, Color c, int every)
    {
        var mx = (x0 + x1) * 0.5f;
        var my = (y0 + y1) * 0.5f + sag;
        var n = Math.Max(2, Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0)) + (int)MathF.Abs(sag) * 2);
        for (var i = 0; i <= n; i += every)
        {
            var t = i / (float)n;
            var u = 1f - t;
            var x = u * u * x0 + 2f * u * t * mx + t * t * x1;
            var y = u * u * y0 + 2f * u * t * my + t * t * y1;
            Pixel(sb, (int)MathF.Round(x), (int)MathF.Round(y), c);
        }
    }

    // ------------------------------------------------------------------ overlay (after lighting)

    public void DrawOverlay(SpriteBatch sb, FishingSession s, FishingFx fx, in FishingRig rig, float camX, float camY,
        string? catchIcon)
    {
        _camX = camX;
        _camY = camY;
        var hx = Sx(rig.FeetX);
        var headY = Sy(rig.FeetY) - 28;

        if (s.Phase == FishingPhase.Charging)
            DrawPower(sb, s.Power, fx.Time, hx, headY - 10);
        if (s.Phase == FishingPhase.Bite)
            DrawAlert(sb, fx.SinceBite, hx, headY - 6);
        if (fx.Meter > 0.02f && s.Bar is not null && s.FishMotion is not null)
            DrawMeter(sb, s, fx, hx, Sy(rig.FeetY));
        if (s.Phase == FishingPhase.Result && s.Outcome == FishingOutcome.Caught && catchIcon is not null)
            DrawHeldCatch(sb, s, fx, catchIcon, hx, headY);
    }

    private void DrawPower(SpriteBatch sb, float power, float time, int cx, int y)
    {
        const int w = 26;
        var x = cx - w / 2;
        Rect(sb, x - 1, y - 1, w + 2, 7, C("ink"));
        Rect(sb, x, y, w, 5, C("night"));
        var fill = (int)MathF.Round(w * power);
        var c = power > 0.9f ? ((int)(time * 16f) % 2 == 0 ? C("white") : C("neongreen"))
            : power > 0.6f ? C("signalgreen")
            : power > 0.3f ? C("signalyellow")
            : C("coral");
        Rect(sb, x, y, fill, 5, c);
        Rect(sb, x, y, fill, 1, Color.Lerp(c, C("white"), 0.45f));
        // sweet-spot notch
        Rect(sb, x + w - 3, y - 2, 1, 9, C("cream"));
    }

    private void DrawAlert(SpriteBatch sb, float since, int cx, int y)
    {
        var pop = since < 0.12f ? (int)MathF.Round((0.12f - since) * 40f) : 0;
        var wobble = (int)MathF.Round(MathF.Sin(since * 30f) * (since < 0.4f ? 1f : 0f));
        var x = cx - 1 + wobble;
        var top = y - 12 - pop;
        var ink = C("ink");
        Rect(sb, x - 1, top - 1, 5, 9, ink);
        Rect(sb, x - 1, top + 9, 5, 4, ink);
        Rect(sb, x, top, 3, 7, C("signalyellow"));
        Rect(sb, x, top, 1, 6, C("cream"));
        Rect(sb, x, top + 10, 3, 2, C("signalyellow"));
    }

    private void DrawMeter(SpriteBatch sb, FishingSession s, FishingFx fx, int playerX, int feetY)
    {
        var slide = (int)MathF.Round((1f - fx.Meter) * 36f);
        var px = playerX + 18 + slide;
        if (px + PanelW + 10 > 480)
            px = playerX - 18 - PanelW - 10 - slide;
        var py = Math.Clamp(feetY - PanelH + 8, 4, 270 - PanelH - 4);
        if (fx.SinceSlip < 0.05f)
            px += (int)(fx.Time * 60f) % 2 == 0 ? 1 : -1;

        var ink = C("ink");
        // wooden frame
        Rect(sb, px - 1, py - 1, PanelW + 2, PanelH + 2, ink);
        Rect(sb, px, py, PanelW, PanelH, C("woodmid"));
        Rect(sb, px, py, PanelW, 1, C("woodlight"));
        Rect(sb, px, py, 1, PanelH, C("woodlight"));
        Rect(sb, px, py + PanelH - 1, PanelW, 1, C("bark"));
        Rect(sb, px + PanelW - 1, py, 1, PanelH, C("bark"));
        for (var gy = py + 9; gy < py + PanelH - 4; gy += 13)
            Rect(sb, px + 2, gy, 2, 1, C("wood"));
        // brass rivets
        foreach (var (rx, ry) in new[] { (px + 2, py + 2), (px + PanelW - 3, py + 2), (px + 2, py + PanelH - 3), (px + PanelW - 3, py + PanelH - 3) })
            Pixel(sb, rx, ry, C("brass"));

        // perfect gem on the cap
        var gem = s.Perfect ? ((int)(fx.Time * 5f) % 3 == 0 ? C("cream") : C("gold")) : C("bark");
        Rect(sb, px + PanelW / 2 - 1, py + 1, 3, 3, ink);
        Pixel(sb, px + PanelW / 2, py + 2, gem);

        // water track
        var tx = px + 5;
        var tw = 12;
        var top = py + 6;
        var bottom = top + TrackH;
        Rect(sb, tx - 1, top - 1, tw + 2, TrackH + 2, ink);
        string[] bands = { "lagoon", "harbor", "deepwater", "abyss" };
        var bandH = TrackH / bands.Length;
        for (var b = 0; b < bands.Length; b++)
        {
            Rect(sb, tx, top + b * bandH, tw, bandH, C(bands[b]));
            if (b > 0)
            {
                for (var i = 0; i < tw; i += 2)
                    Pixel(sb, tx + i + (b % 2), top + b * bandH, C(bands[b - 1]));
            }
        }

        for (var i = 0; i < 4; i++)
        {
            var bubY = bottom - 2 - (int)((fx.Time * (14f + i * 3f) + i * 31f) % (TrackH - 4));
            Pixel(sb, tx + 2 + i * 3, bubY, C("waterlight") * 0.8f);
        }

        // catch bar
        var bar = s.Bar!;
        var barTop = bottom - (int)MathF.Round(bar.Top * TrackH);
        var barH = Math.Max(3, (int)MathF.Round(bar.Size * TrackH));
        var fill = s.InBar ? C("signalgreen") * 0.8f : C("jade") * 0.65f;
        var edge = s.InBar ? C("neongreen") : C("emerald");
        Rect(sb, tx, barTop, tw, barH, fill);
        Rect(sb, tx, barTop, tw, 1, edge);
        Rect(sb, tx, barTop + barH - 1, tw, 1, edge);
        Rect(sb, tx, barTop + 1, 1, barH - 2, Color.Lerp(edge, C("white"), 0.3f) * 0.7f);

        // fish
        var fishY = bottom - (int)MathF.Round(s.FishMotion!.Position * TrackH);
        var shake = s.InBar ? ((int)(fx.Time * 45f) % 2 == 0 ? 1 : -1) : 0;
        DrawFishGlyph(sb, tx + 2 + shake, fishY - 2);

        // progress gauge
        var gx = px + 21;
        Rect(sb, gx - 1, top - 1, 6, TrackH + 2, ink);
        Rect(sb, gx, top, 4, TrackH, C("night"));
        var p = Math.Clamp(s.Progress, 0f, 1f);
        var ph = (int)MathF.Round(p * TrackH);
        var pc = p < 0.33f ? C("signalred") : p < 0.66f ? C("signalyellow") : C("signalgreen");
        Rect(sb, gx, bottom - ph, 4, ph, pc);
        if (ph > 0)
            Rect(sb, gx, bottom - ph, 4, 1, Color.Lerp(pc, C("white"), 0.5f));
        Rect(sb, gx, bottom - ph, 1, ph, Color.Lerp(pc, C("white"), 0.25f));

        // reel crank on the side
        var kx = px + PanelW + 4;
        var ky = py + PanelH - 14;
        Rect(sb, kx - 3, ky - 3, 7, 7, ink);
        Rect(sb, kx - 2, ky - 2, 5, 5, C("steel"));
        Pixel(sb, kx - 1, ky - 1, C("chrome"));
        var ax = kx + (int)MathF.Round(MathF.Cos(fx.ReelAngle) * 5f);
        var ay = ky + (int)MathF.Round(MathF.Sin(fx.ReelAngle) * 5f);
        Curve(sb, kx, ky, ax, ay, 0f, C("lead"), 1);
        Rect(sb, ax - 1, ay - 1, 3, 3, ink);
        Pixel(sb, ax, ay, C("toast"));
    }

    private void DrawFishGlyph(SpriteBatch sb, int x, int y)
    {
        var w = FishGlyph[0].Length;
        for (var r = 0; r < FishGlyph.Length; r++)
        for (var c = 0; c < w; c++)
        {
            var ch = FishGlyph[r][c];
            if (ch == '.')
                continue;
            var col = ch switch
            {
                'b' => C("ink"),
                's' => C("tinlight"),
                'l' => C("silver"),
                'e' => C("ink"),
                _ => C("tin")
            };
            Pixel(sb, x + c - 1, y + r, col);
        }
    }

    private void DrawHeldCatch(SpriteBatch sb, FishingSession s, FishingFx fx, string icon, int cx, int headY)
    {
        if (!_sprites.TryGet(icon, out var tex))
            return;
        var rise = Math.Min(1f, s.PhaseTime / 0.25f);
        var bob = (int)MathF.Round(MathF.Sin(fx.Time * 4f) * 1f);
        var x = cx - tex.Width / 2;
        var y = headY - tex.Height + 4 - (int)MathF.Round(rise * 6f) + bob;
        sb.Draw(tex, new Rectangle(x, y, tex.Width, tex.Height), Color.White);

        var spark = s.Perfect ? C("gold") : C("cream");
        for (var i = 0; i < (s.Perfect ? 6 : 4); i++)
        {
            var a = fx.Time * 2.4f + i * MathF.PI * 2f / (s.Perfect ? 6 : 4);
            var r = 12f + MathF.Sin(fx.Time * 6f + i) * 2f;
            var sx = cx + (int)MathF.Round(MathF.Cos(a) * r);
            var sy = y + tex.Height / 2 + (int)MathF.Round(MathF.Sin(a) * r * 0.7f);
            Pixel(sb, sx, sy, spark);
            if ((int)(fx.Time * 10f + i) % 3 == 0)
            {
                Pixel(sb, sx - 1, sy, spark * 0.6f);
                Pixel(sb, sx + 1, sy, spark * 0.6f);
                Pixel(sb, sx, sy - 1, spark * 0.6f);
                Pixel(sb, sx, sy + 1, spark * 0.6f);
            }
        }
    }
}
