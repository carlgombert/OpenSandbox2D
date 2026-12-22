using OpenSandbox2D.Combat.Melee;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Rendering.Fx;

/// <summary>
/// Draws melee body mechanics and FX at native pixel resolution using only <see cref="Palette"/> colors
/// and <see cref="SpriteFactory"/> textures: 3/4 extended strikes, guard arms, clinch holds, airborne throws,
/// KO stars, daze meters, motion smears and impact bursts.
/// </summary>
public sealed class MeleePainter
{
    private readonly SpriteFactory _sprites;
    private float _camX;
    private float _camY;

    public MeleePainter(SpriteFactory sprites) => _sprites = sprites;

    private Texture2D Px => _sprites.WhitePixel;

    public void SetCamera(float camX, float camY)
    {
        _camX = camX;
        _camY = camY;
    }

    private int ToX(float wx) => PixelSnap.ToScreen(wx, _camX);
    private int ToY(float wy) => PixelSnap.ToScreen(wy, _camY);

    /// <summary>Draws a body with full 3/4 melee pose transforms (lean, lift, lying KO/down, limbs, guard, clinch).</summary>
    public void DrawBody(
        SpriteBatch sb,
        Texture2D tex,
        Texture2D? silhouette,
        CharacterDef sheet,
        float footX,
        float footY,
        int baseColumn,
        in MeleeBodyPose pose,
        MeleeFx fx,
        string actorId,
        bool showDazeBar = false)
    {
        var col = pose.Column ?? baseColumn;
        var src = sheet.SourceRect(pose.Facing, col);

        // Ground shadow (always stays anchored on ground when airborne or hopping)
        var shadowAlpha = pose.Z > 1f ? Math.Clamp(0.42f - pose.Z * 0.012f, 0.18f, 0.42f) : 0.34f;
        var shadowW = pose.Lying ? 16 : (pose.Z > 2f ? 8 : 10);
        var shadowH = pose.Lying ? 4 : 3;
        var shadowX = pose.Lying
            ? ToX(footX + (pose.Rotation >= 0f ? 2f : -2f)) - shadowW / 2
            : ToX(footX) - shadowW / 2;
        sb.Draw(Px, new Rectangle(shadowX, ToY(footY) - 1, shadowW, shadowH), Palette.Black * shadowAlpha);

        // Anchor rotation around the feet (same anchor as CombatPainter.DrawCorpse so lying reads cleanly)
        var drawFootX = footX + pose.OffsetX;
        var drawFootY = footY + pose.OffsetY - pose.Z;
        var pos = new Vector2(ToX(drawFootX), ToY(drawFootY));
        var origin = new Vector2(sheet.FrameWidth * 0.5f, sheet.FrameHeight - 1f);

        // Back-facing strike limb renders behind the torso when attacking North
        var attackNorth = pose.ActiveLimbMove != MeleeMove.None && pose.DirY < -0.45f;
        if (attackNorth)
            DrawActiveLimb(sb, drawFootX, drawFootY, pose);

        sb.Draw(tex, pos, src, Color.White, pose.Rotation, origin, 1f, SpriteEffects.None, 0f);

        // Hit / block silhouette flash
        if (silhouette is not null && fx.TryGetFlash(actorId, out var flash, out var isBlock))
        {
            var tint = isBlock ? Palette.Sky * (flash * 0.7f) : Palette.White * (flash * 0.85f);
            sb.Draw(silhouette, pos, src, tint, pose.Rotation, origin, 1f, SpriteEffects.None, 0f);
        }

        // Foreground limb / guard / clinch cues
        if (!attackNorth && pose.ActiveLimbMove != MeleeMove.None)
            DrawActiveLimb(sb, drawFootX, drawFootY, pose);

        if (pose.ShowGuard)
            DrawGuardArms(sb, drawFootX, drawFootY, pose);

        if (pose.ShowClinchArms)
            DrawClinchArms(sb, drawFootX, drawFootY, pose);

        if (pose.ShowTelegraph)
            DrawTelegraph(sb, drawFootX, drawFootY, fx.Clock);

        // KO stars (distinct from death!) or groggy indicator
        if (pose.ShowKoStars)
        {
            var headX = footX + (pose.Rotation >= 0f ? 11f : -11f);
            var headY = footY - 4f;
            DrawKoStars(sb, headX, headY, fx.Clock, large: true);
        }
        else if (pose.ShowGroggy)
        {
            DrawKoStars(sb, drawFootX, drawFootY - 22f, fx.Clock * 0.85f, large: false);
        }

        // Struggle escape bar while held
        if (pose.IsHeld && pose.EscapeFraction > 0.01f)
            DrawMiniBar(sb, drawFootX, drawFootY - 24f, pose.EscapeFraction, Palette.Sky, Palette.Ink);
        // Subtle daze bar above non-player fighters once dazed
        else if (showDazeBar && pose.DazeFraction > 0.04f && !pose.ShowKoStars)
        {
            var fill = pose.DazeFraction >= 0.7f ? Palette.Gold : Palette.Named("amber");
            DrawMiniBar(sb, drawFootX, drawFootY - 24f, pose.DazeFraction, fill, Palette.Ink);
        }
    }

    private void DrawActiveLimb(SpriteBatch sb, float fx, float fy, in MeleeBodyPose pose)
    {
        var dx = pose.DirX;
        var dy = pose.DirY;
        var px = -dy;
        var py = dx;
        var p = pose.LimbProgress;

        switch (pose.ActiveLimbMove)
        {
            case MeleeMove.Jab:
            case MeleeMove.Cross:
            {
                var reach = pose.ActiveLimbMove == MeleeMove.Cross ? 9.5f : 8f;
                var shX = fx + px * (pose.ActiveLimbMove == MeleeMove.Cross ? -2f : 2f);
                var shY = fy - 11f;
                var tipX = shX + dx * reach;
                var tipY = shY + dy * reach * 0.72f;
                DrawSegment(sb, shX, shY, tipX, tipY, Palette.Coat, 2);
                DrawFist(sb, tipX, tipY, Palette.Skin, Palette.SkinShadow);
                break;
            }

            case MeleeMove.Hook:
            {
                // Sweeping wide haymaker arc
                var sweep = (p - 0.5f) * 1.4f;
                var cos = MathF.Cos(sweep);
                var sin = MathF.Sin(sweep);
                var adx = dx * cos - dy * sin;
                var ady = dx * sin + dy * cos;
                var shX = fx + px * 2f;
                var shY = fy - 11f;
                var tipX = shX + adx * 10.5f;
                var tipY = shY + ady * 7.5f;
                DrawSegment(sb, shX, shY, tipX, tipY, Palette.Coat, 2);
                DrawFist(sb, tipX, tipY, Palette.Skin, Palette.SkinShadow);
                break;
            }

            case MeleeMove.Kick:
            {
                var hipX = fx;
                var hipY = fy - 6f;
                var tipX = hipX + dx * 11f;
                var tipY = hipY + dy * 7.5f - 1.5f;
                DrawSegment(sb, hipX, hipY, tipX, tipY, Palette.Denim, 2);
                DrawFist(sb, tipX, tipY, Palette.Ink, Palette.Slate); // boot
                break;
            }

            case MeleeMove.Shove:
            case MeleeMove.Release:
            {
                // Both hands thrust forward
                var shY = fy - 11f;
                for (var s = -1; s <= 1; s += 2)
                {
                    var sx = fx + px * (s * 2.5f);
                    var tx = sx + dx * 7.5f;
                    var ty = shY + dy * 5.2f;
                    DrawSegment(sb, sx, shY, tx, ty, Palette.Coat, 1);
                    DrawFist(sb, tx, ty, Palette.Skin, Palette.SkinShadow);
                }
                break;
            }

            case MeleeMove.Grab:
            {
                var shY = fy - 11f;
                for (var s = -1; s <= 1; s += 2)
                {
                    var sx = fx + px * (s * 3f);
                    var tx = sx + dx * 7f - px * (s * 0.8f);
                    var ty = shY + dy * 4.8f;
                    DrawSegment(sb, sx, shY, tx, ty, Palette.Coat, 1);
                    Dot(sb, tx, ty, Palette.Skin);
                }
                break;
            }

            case MeleeMove.Knee:
            {
                var hipX = fx + dx * 2f;
                var hipY = fy - 6f;
                var kneeX = hipX + dx * 5.5f;
                var kneeY = hipY - 3.5f + dy * 2f;
                DrawSegment(sb, hipX, hipY, kneeX, kneeY, Palette.Denim, 2);
                Dot(sb, kneeX, kneeY, Palette.Paper * 0.8f);
                break;
            }

            case MeleeMove.GroundPound:
            {
                var shX = fx + dx * 2f;
                var shY = fy - 9f;
                var tx = fx + dx * 5.5f;
                var ty = fy - 2f + dy * 2f;
                DrawSegment(sb, shX, shY, tx, ty, Palette.Coat, 2);
                DrawFist(sb, tx, ty, Palette.Skin, Palette.SkinShadow);
                break;
            }
        }
    }

    private void DrawGuardArms(SpriteBatch sb, float fx, float fy, in MeleeBodyPose pose)
    {
        var dx = pose.DirX;
        var dy = pose.DirY;
        var px = -dy;
        var gx = fx + dx * 3.5f;
        var gy = fy - 11.5f + dy * 2f;

        // Two compact raised guard forearms in front of face/chest
        var sx = ToX(gx);
        var sy = ToY(gy);
        var spread = MathF.Abs(px) > 0.3f ? 2 : 1;
        sb.Draw(Px, new Rectangle(sx - spread - 1, sy - 2, 2, 4), Palette.SkinMid);
        sb.Draw(Px, new Rectangle(sx - spread - 1, sy - 2, 2, 2), Palette.Skin);
        sb.Draw(Px, new Rectangle(sx + spread, sy - 2, 2, 4), Palette.SkinMid);
        sb.Draw(Px, new Rectangle(sx + spread, sy - 2, 2, 2), Palette.Skin);
        // Subtle guard rim highlight
        sb.Draw(Px, new Rectangle(sx - spread - 1, sy - 3, spread * 2 + 3, 1), Palette.Sky * 0.7f);
    }

    private void DrawClinchArms(SpriteBatch sb, float fx, float fy, in MeleeBodyPose pose)
    {
        var dx = pose.DirX;
        var dy = pose.DirY;
        var px = -dy;
        var py = dx;
        var holdY = pose.RearHold ? fy - 9.5f : fy - 11.5f;

        for (var s = -1; s <= 1; s += 2)
        {
            var shX = fx + px * (s * 3.2f);
            var shY = holdY + py * (s * 1.2f);
            var gripX = fx + dx * 7.5f + px * (s * 2.2f);
            var gripY = holdY + dy * 5.5f + py * (s * 0.9f);
            DrawSegment(sb, shX, shY, gripX, gripY, Palette.Coat, 1);
            Dot(sb, gripX, gripY, Palette.Skin);
        }
    }

    private void DrawTelegraph(SpriteBatch sb, float fx, float fy, float clock)
    {
        // Crisp 4-pixel yellow-white glint over the shoulder during heavy wind-up
        var x = ToX(fx);
        var y = ToY(fy - 23f);
        var bright = ((int)(clock * 20f) & 1) == 0 ? Palette.White : Palette.Gold;
        sb.Draw(Px, new Rectangle(x, y - 1, 1, 3), bright);
        sb.Draw(Px, new Rectangle(x - 1, y, 3, 1), bright);
    }

    private void DrawKoStars(SpriteBatch sb, float cx, float cy, float clock, bool large)
    {
        var count = large ? 3 : 2;
        var rx = large ? 6.5f : 4.2f;
        var ry = large ? 2.6f : 1.7f;
        for (var i = 0; i < count; i++)
        {
            var a = clock * 3.6f + i * (MathF.PI * 2f / count);
            var sx = cx + MathF.Cos(a) * rx;
            var sy = cy + MathF.Sin(a) * ry;
            var col = i == 0 ? Palette.Gold : (i == 1 ? Palette.Named("signalyellow") : Palette.Cream);
            var x = ToX(sx);
            var y = ToY(sy);
            sb.Draw(Px, new Rectangle(x, y, 1, 1), col);
            if (large)
            {
                sb.Draw(Px, new Rectangle(x - 1, y, 1, 1), col * 0.65f);
                sb.Draw(Px, new Rectangle(x + 1, y, 1, 1), col * 0.65f);
            }
        }
    }

    private void DrawMiniBar(SpriteBatch sb, float cx, float y, float fraction, Color fill, Color bg)
    {
        const int w = 12;
        const int h = 2;
        var x = ToX(cx) - w / 2;
        var sy = ToY(y);
        sb.Draw(Px, new Rectangle(x - 1, sy - 1, w + 2, h + 2), bg * 0.75f);
        var fw = Math.Clamp((int)MathF.Round(w * fraction), 0, w);
        if (fw > 0)
            sb.Draw(Px, new Rectangle(x, sy, fw, h), fill);
    }

    /// <summary>Draws dust rings on the ground (under actors).</summary>
    public void DrawGroundFx(SpriteBatch sb, MeleeFx fx)
    {
        foreach (var d in fx.Dusts)
        {
            var t = d.Age01;
            var r = 2f + d.MaxRadius * t;
            var alpha = (1f - t) * 0.65f;
            var col = Palette.Dust * alpha;
            const int dots = 8;
            for (var i = 0; i < dots; i++)
            {
                var a = i * (MathF.PI * 2f / dots) + t * 0.5f;
                var px = d.X + MathF.Cos(a) * r;
                var py = d.Y + MathF.Sin(a) * r * 0.55f;
                sb.Draw(Px, new Rectangle(ToX(px), ToY(py), 2, 1), col);
            }
        }
    }

    /// <summary>Draws active swing smears and impact bursts above actors.</summary>
    public void DrawAirFx(SpriteBatch sb, MeleeFx fx)
    {
        // Motion smears
        foreach (var arc in fx.Arcs)
        {
            var t = arc.Age01;
            var alpha = (1f - t) * 0.78f;
            var baseCol = arc.Move is MeleeMove.Hook or MeleeMove.Kick
                ? Palette.Cream * alpha
                : Palette.Paper * (alpha * 0.85f);
            var cy = arc.Y - (arc.Move == MeleeMove.Kick ? 6f : 11f);
            var angle = MathF.Atan2(arc.DirY, arc.DirX);
            var span = arc.Move == MeleeMove.Hook ? 1.5f : arc.Move == MeleeMove.Shove ? 1.1f : 0.75f;
            var steps = 6;
            for (var i = 0; i <= steps; i++)
            {
                var u = i / (float)steps - 0.5f;
                var a = angle + u * span;
                var r = arc.Reach * (0.75f + 0.25f * t);
                var sx = arc.X + MathF.Cos(a) * r;
                var sy = cy + MathF.Sin(a) * r * 0.7f;
                sb.Draw(Px, new Rectangle(ToX(sx), ToY(sy), i is 2 or 3 or 4 ? 2 : 1, 1), baseCol);
            }
        }

        // Impact bursts
        foreach (var b in fx.Bursts)
        {
            var t = b.Age01;
            var alpha = 1f - t;
            var r = 2f + b.Radius * t;
            var core = b.Kind switch
            {
                MeleeBurstKind.Block => Palette.Sky,
                MeleeBurstKind.Counter => Palette.Gold,
                MeleeBurstKind.Ko => Palette.Named("signalyellow"),
                MeleeBurstKind.Slam => Palette.Cream,
                MeleeBurstKind.BreakFree => Palette.Sky,
                _ => Palette.White
            };
            var outer = b.Kind switch
            {
                MeleeBurstKind.Block => Palette.Paper,
                MeleeBurstKind.Counter => Palette.Named("coral"),
                MeleeBurstKind.Ko => Palette.Gold,
                MeleeBurstKind.Slam => Palette.Dust,
                MeleeBurstKind.BreakFree => Palette.White,
                _ => Palette.Named("signalyellow")
            };

            var cx = ToX(b.X);
            var cy = ToY(b.Y);
            if (t < 0.45f)
                sb.Draw(Px, new Rectangle(cx - 1, cy - 1, 3, 3), core * alpha);

            var rays = b.Kind is MeleeBurstKind.Ko or MeleeBurstKind.Slam or MeleeBurstKind.Counter ? 8 : 6;
            for (var i = 0; i < rays; i++)
            {
                var a = i * (MathF.PI * 2f / rays) + 0.25f;
                var rx = b.X + MathF.Cos(a) * r;
                var ry = b.Y + MathF.Sin(a) * r * 0.75f;
                sb.Draw(Px, new Rectangle(ToX(rx), ToY(ry), 1, 1), outer * alpha);
                if (r > 4f)
                {
                    var rx2 = b.X + MathF.Cos(a) * (r * 0.6f);
                    var ry2 = b.Y + MathF.Sin(a) * (r * 0.45f);
                    sb.Draw(Px, new Rectangle(ToX(rx2), ToY(ry2), 1, 1), core * (alpha * 0.85f));
                }
            }
        }
    }

    private void DrawSegment(SpriteBatch sb, float x0, float y0, float x1, float y1, Color color, int thickness)
    {
        var dx = x1 - x0;
        var dy = y1 - y0;
        var steps = Math.Max(2, (int)MathF.Ceiling(MathF.Sqrt(dx * dx + dy * dy)));
        for (var i = 0; i <= steps; i++)
        {
            var t = i / (float)steps;
            var x = ToX(x0 + dx * t);
            var y = ToY(y0 + dy * t);
            sb.Draw(Px, new Rectangle(x, y, thickness, thickness), color);
        }
    }

    private void DrawFist(SpriteBatch sb, float x, float y, Color light, Color dark)
    {
        var sx = ToX(x);
        var sy = ToY(y);
        sb.Draw(Px, new Rectangle(sx - 1, sy - 1, 3, 3), dark);
        sb.Draw(Px, new Rectangle(sx - 1, sy - 1, 2, 2), light);
    }

    private void Dot(SpriteBatch sb, float x, float y, Color color) =>
        sb.Draw(Px, new Rectangle(ToX(x), ToY(y), 1, 1), color);
}
