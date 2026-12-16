using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Rendering.Fx;

/// <summary>What the reticle should show this frame (virtual-screen pixels).</summary>
public readonly record struct CrosshairState(
    int X,
    int Y,
    bool Armed,
    bool Drawn,
    int Gap,
    int Ammo,
    int MagazineSize,
    bool Reloading,
    float ReloadProgress,
    float HitMarker,
    bool HitKill,
    bool HitCrit = false);

/// <summary>
/// Draws combat at native pixel resolution using palette colors only: guns, corpses, severed limbs,
/// visible body gore, blood, casings, tracers, muzzle flashes, sparks and the crosshair. Positions are drawn world pixels.
/// </summary>
public sealed class CombatPainter : IDisposable
{
    private readonly SpriteFactory _sprites;
    private readonly BodyGoreAtlas _gore = new();
    private float _camX;
    private float _camY;

    public CombatPainter(SpriteFactory sprites) => _sprites = sprites;

    public BodyGoreAtlas Gore => _gore;

    public void Dispose() => _gore.Dispose();

    private Texture2D Px => _sprites.WhitePixel;

    public void SetCamera(float camX, float camY)
    {
        _camX = camX;
        _camY = camY;
    }

    // ---- ground layer (under actors) -------------------------------------------------------

    public void DrawGround(
        SpriteBatch sb,
        CombatFx fx,
        IReadOnlyList<Projectile> projectiles,
        IEnumerable<BodyRef> dead,
        Func<float, float, bool>? visibleAt = null)
    {
        foreach (var m in fx.Scorches)
        {
            if (visibleAt is null || visibleAt(m.X, m.Y))
                DrawScorch(sb, m);
        }

        foreach (var body in dead)
        {
            if (visibleAt is null || visibleAt(body.FootX, body.FootY))
                DrawPool(sb, body, fx.TryGetCorpse(body.Id, out var c) ? c : null);
        }

        foreach (var limb in fx.Limbs)
        {
            if (limb.Resting && limb.Pool > 0.02f && (visibleAt is null || visibleAt(limb.X, limb.Y)))
                DrawLimbPool(sb, limb);
        }

        foreach (var s in fx.Splats)
        {
            if (visibleAt is null || visibleAt(s.X, s.Y))
                DrawSplat(sb, s);
        }

        foreach (var st in fx.Streaks)
        {
            if (visibleAt is null || visibleAt(st.X, st.Y))
                DrawBloodStreak(sb, st);
        }

        foreach (ref readonly var p in fx.Particles.Items)
        {
            if (visibleAt is not null && !visibleAt(p.X, p.Y))
                continue;
            if (p.Resting)
                DrawResting(sb, p);
            else if (p.Kind is ParticleKind.Casing or ParticleKind.Shell or ParticleKind.Blood or ParticleKind.Gore && p.Z > 1f)
                Dot(sb, p.X, p.Y, Palette.Black * 0.3f); // tiny shadow under falling brass, blood and gore
        }

        foreach (var g in fx.Gibs)
        {
            if (visibleAt is not null && !visibleAt(g.X, g.Y))
                continue;
            if (g.Resting)
                DrawGib(sb, g);
            else if (g.Z > 1f)
                sb.Draw(Px, new Rectangle(ToX(g.X) - 1, ToY(g.Y), 3, 2), Palette.Black * 0.3f);
        }

        foreach (var limb in fx.Limbs)
        {
            if (visibleAt is not null && !visibleAt(limb.X, limb.Y))
                continue;
            if (limb.Resting)
                DrawSeveredLimb(sb, limb);
            else if (limb.Z > 1f)
                sb.Draw(Px, new Rectangle(ToX(limb.X) - 2, ToY(limb.Y), 4, 2), Palette.Black * 0.3f);
        }

        var shadow = Palette.Black * 0.35f;
        foreach (var p in projectiles)
        {
            if (!p.Alive)
                continue;
            if (visibleAt is not null && !visibleAt(p.X, p.Y))
                continue;
            Dot(sb, p.X, p.Y, shadow);
            if (!p.Pellet)
                Dot(sb, p.X - p.Vx / MathF.Max(1f, p.Speed), p.Y - p.Vy / MathF.Max(1f, p.Speed), shadow);
        }
    }

    private void DrawScorch(SpriteBatch sb, ScorchMark m)
    {
        var rx = MathF.Max(4f, m.Radius);
        var ry = rx * 0.55f;
        var seed = (uint)m.Seed | 1u;
        var core = Palette.Named("coal") * 0.65f;
        var rim = Palette.Named("soot") * 0.4f;
        var step = rx > 16f ? 2 : 1;
        for (var y = -(int)ry - 1; y <= (int)ry + 1; y += step)
        for (var x = -(int)rx - 1; x <= (int)rx + 1; x += step)
        {
            var d = (x * x) / (rx * rx) + (y * y) / (ry * ry);
            var cell = seed ^ (uint)((x + 64) * 73856093) ^ (uint)((y + 64) * 19349663);
            if (d > 0.78f + Next(ref cell) * 0.35f)
                continue;
            sb.Draw(Px, new Rectangle(ToX(m.X + x), ToY(m.Y + y), step, step), d < 0.4f ? core : rim);
        }
    }

    private void DrawSplat(SpriteBatch sb, Splat s)
    {
        var h = (uint)s.Seed | 1u;
        var n = 2 + s.Size * 2;
        var r = 1f + s.Size;
        Dot(sb, s.X, s.Y, Palette.Blood);
        for (var k = 0; k < n; k++)
        {
            var dx = (Next(ref h) * 2f - 1f) * r;
            var dy = (Next(ref h) * 2f - 1f) * r * 0.6f;
            Dot(sb, s.X + dx, s.Y + dy, k % 4 == 3 ? Palette.Named("maroon") : Palette.Blood);
        }
    }

    private void DrawPool(SpriteBatch sb, BodyRef body, Corpse? corpse)
    {
        var grow = corpse?.Pool ?? 1f;
        if (grow <= 0.02f)
            return;
        var damage = body.Damage;
        var oblit = damage.IsObliterated || (corpse?.Obliterated == true);
        var dir = corpse?.Dir ?? CorpseDir(body.Id);
        var ease = 1f - (1f - grow) * (1f - grow);
        var extra = oblit ? 6.5f : damage.IsDecapitated ? 2.8f : (damage.Severed != DismemberedParts.None ? 1.5f : 0f);
        var rx = (oblit ? 4.5f : 2f) + (8f + extra) * ease;
        var ry = rx * 0.54f;
        var cx = oblit
            ? body.FootX
            : body.FootX + dir * (damage.IsDecapitated ? 11f : 9f);
        var cy = body.FootY + 1f;
        var seed = (uint)StableHash.Of(body.Id) | 1u;
        var dark = Palette.Named("oxblood");
        var mid = Palette.Blood;
        var bright = Palette.Named("crimson");
        for (var y = -(int)ry - 1; y <= (int)ry + 1; y++)
        for (var x = -(int)rx - 1; x <= (int)rx + 1; x++)
        {
            var d = (x * x) / (rx * rx) + (y * y) / (ry * ry);
            var cell = seed ^ (uint)((x + 64) * 73856093) ^ (uint)((y + 64) * 19349663);
            var wobble = Next(ref cell) * (oblit ? 0.52f : 0.35f);
            if (d > 0.85f + wobble)
                continue;
            var col = d < 0.35f ? dark : (oblit && d > 0.72f ? bright : mid);
            Dot(sb, cx + x, cy + y, col);
        }

        if (rx > 4f)
            Dot(sb, cx - rx * 0.35f, cy - ry * 0.35f, bright);
        if (oblit)
        {
            // Exposed bone & torn tissue flecks in the blast gore crater
            Dot(sb, cx - 2f, cy - 1f, Palette.Named("bone"));
            Dot(sb, cx + 3f, cy + 1f, Palette.Named("salmon"));
            Dot(sb, cx + 1f, cy - 2f, Palette.Named("maroon"));
        }
    }

    private void DrawBloodStreak(SpriteBatch sb, BloodStreak st)
    {
        var h = (uint)st.Seed | 1u;
        var steps = Math.Max(3, (int)MathF.Ceiling(st.Length));
        var ox = Palette.Named("oxblood");
        var bl = Palette.Blood;
        var cr = Palette.Named("crimson");
        for (var i = 0; i <= steps; i++)
        {
            var t = i / (float)steps;
            var px = st.X + st.DirX * (st.Length * t);
            var py = st.Y + st.DirY * (st.Length * t);
            var jitter = (Next(ref h) - 0.5f) * 1.4f;
            var col = t < 0.35f ? ox : (t < 0.75f ? bl : cr * 0.85f);
            Dot(sb, px - st.DirY * jitter, py + st.DirX * jitter, col);
            if (t < 0.55f)
                Dot(sb, px + st.DirY * 0.8f, py - st.DirX * 0.8f, bl);
        }
    }

    public void DrawGib(SpriteBatch sb, GoreGib g)
    {
        var x = g.X;
        var y = g.Y - g.Z;
        var flip = ((int)MathF.Abs(g.Angle * 2f) & 1) == 0;
        switch (g.Kind)
        {
            case 1: // Rib / bone splinter
                Dot(sb, x, y, Palette.Named("bone"));
                Dot(sb, x + (flip ? 1 : -1), y, Palette.Named("ivory"));
                Dot(sb, x + (flip ? 2 : -2), y + 1, Palette.Blood);
                break;
            case 2: // Viscera / organ chunk
                Dot(sb, x, y, Palette.Named("maroon"));
                Dot(sb, x + 1, y, Palette.Named("crimson"));
                Dot(sb, x, y + 1, Palette.Named("oxblood"));
                Dot(sb, x + 1, y + 1, Palette.Blood);
                break;
            case 3: // Skull shard
                Dot(sb, x, y, Palette.Named("ivory"));
                Dot(sb, x + 1, y, Palette.Named("bone"));
                Dot(sb, x, y + 1, Palette.Named("oxblood"));
                break;
            default: // Chunky meat gib
                Dot(sb, x, y, Palette.Named("oxblood"));
                Dot(sb, x + 1, y, Palette.Blood);
                Dot(sb, x + (flip ? 2 : -1), y, Palette.Named("crimson"));
                Dot(sb, x + (flip ? 1 : 0), y + 1, Palette.Named("salmon"));
                break;
        }
    }

    public void DrawWallBlood(SpriteBatch sb, WallBlood wb)
    {
        var h = (uint)wb.Seed | 1u;
        var ox = Palette.Named("oxblood");
        var bl = Palette.Blood;
        var cr = Palette.Named("crimson");
        var r = wb.Size + 1;
        Dot(sb, wb.X, wb.Y, ox);
        Dot(sb, wb.X + 1, wb.Y, bl);
        Dot(sb, wb.X - 1, wb.Y + 1, cr);
        for (var i = 0; i < wb.Size * 3; i++)
        {
            var dx = (Next(ref h) * 2f - 1f) * r;
            var dy = (Next(ref h) * 2f - 1f) * r;
            Dot(sb, wb.X + dx, wb.Y + dy, i % 3 == 0 ? ox : bl);
        }
        // Vertical gravity blood drip running down the wall face
        var dripLen = 2 + (int)(Next(ref h) * (wb.Size + 2));
        for (var d = 1; d <= dripLen; d++)
            Dot(sb, wb.X, wb.Y + d, d == dripLen ? cr : bl);
    }

    private void DrawLimbPool(SpriteBatch sb, SeveredLimb limb)
    {
        var ease = 1f - (1f - limb.Pool) * (1f - limb.Pool);
        var rx = 1.5f + (limb.Part == DismemberedParts.Head ? 4.2f : 3f) * ease;
        var ry = rx * 0.52f;
        var seed = (uint)limb.Seed | 1u;
        var dark = Palette.Named("oxblood");
        var mid = Palette.Blood;
        for (var y = -(int)ry - 1; y <= (int)ry + 1; y++)
        for (var x = -(int)rx - 1; x <= (int)rx + 1; x++)
        {
            var d = (x * x) / (rx * rx) + (y * y) / (ry * ry);
            var cell = seed ^ (uint)((x + 32) * 73856093) ^ (uint)((y + 32) * 19349663);
            if (d > 0.8f + Next(ref cell) * 0.35f)
                continue;
            Dot(sb, limb.X + x, limb.Y + y, d < 0.35f ? dark : mid);
        }
    }

    public void DrawSeveredLimb(SpriteBatch sb, SeveredLimb limb)
    {
        if (!_gore.TryGetSeveredLimb(_sprites, limb.SpriteId, limb.Part, out var tex))
            return;
        var pos = new Vector2(ToX(limb.X), ToY(limb.Y - limb.Z));
        var origin = new Vector2(tex.Width * 0.5f, tex.Height * 0.5f);
        sb.Draw(tex, pos, null, Color.White, limb.Angle, origin, 1f, SpriteEffects.None, 0f);
    }

    private void DrawResting(SpriteBatch sb, in Particle p)
    {
        var fade = Math.Clamp(p.Life / 2f, 0f, 1f);
        switch (p.Kind)
        {
            case ParticleKind.Casing:
                if (((int)(p.Spin * 13f) & 1) == 0)
                {
                    Dot(sb, p.X, p.Y, Palette.Named("brass") * fade);
                    Dot(sb, p.X + 1, p.Y, Palette.Named("brassdark") * fade);
                }
                else
                {
                    Dot(sb, p.X, p.Y, Palette.Named("brass") * fade);
                    Dot(sb, p.X, p.Y + 1, Palette.Named("brassdark") * fade);
                }

                break;
            case ParticleKind.Shell:
                Dot(sb, p.X, p.Y, Palette.Named("shirt") * fade);
                Dot(sb, p.X + 1, p.Y, Palette.Named("crimson") * fade);
                Dot(sb, p.X + 2, p.Y, Palette.Named("brass") * fade);
                break;
            case ParticleKind.Gore:
                Dot(sb, p.X, p.Y, p.Color * fade);
                if (p.Size >= 1.5f)
                    Dot(sb, p.X + 1, p.Y, Palette.Named("oxblood") * fade);
                break;
            default:
                Dot(sb, p.X, p.Y, p.Color * fade);
                break;
        }
    }

    // ---- Y-sorted pieces -------------------------------------------------------------------

    /// <summary>Fallen (or falling) body: the south frame toppled around the feet, with visible wounds and dismemberment.</summary>
    public void DrawCorpse(SpriteBatch sb, Npc npc, Corpse? corpse) => DrawCorpse(sb, BodyRef.Of(npc), corpse);

    public void DrawCorpse(SpriteBatch sb, BodyRef body, Corpse? corpse)
    {
        if (body.Damage.IsObliterated || corpse?.Obliterated == true)
            return;

        CharacterDef sheet;
        Texture2D tex;
        Texture2D? sil = null;
        if (_gore.TryGetDamagedCharacter(_sprites, body.Id, body.SpriteId, body.Damage, out sheet, out tex, out sil))
        {
            // Uses cached damaged sheet & silhouette!
        }
        else if (_sprites.TryGetCharacter(body.SpriteId, out sheet, out tex))
        {
            _sprites.TryGetCharacterSilhouette(body.SpriteId, out sil);
        }
        else
        {
            return;
        }

        var fall = corpse?.Fall ?? 1f;
        var dir = corpse?.Dir ?? CorpseDir(body.Id);
        var launchZ = corpse?.Z ?? 0f;
        var angle = corpse is { BlastLaunched: true } && launchZ > 0.5f
            ? dir * MathHelper.PiOver2 + corpse.TumbleAngle
            : (fall >= 1f ? dir * MathHelper.PiOver2 : dir * MathHelper.PiOver2 * fall * fall);
        var hop = launchZ > 0f ? launchZ : (fall < 1f ? MathF.Sin(fall * MathF.PI) * 2f : 0f);
        var src = sheet.SourceRect(Facing.South, 0);
        var footX = body.FootX;
        var footY = body.FootY;
        if (corpse is not null)
        {
            corpse.LastX = footX;
            corpse.LastY = footY;
        }
        if (launchZ > 1f)
            sb.Draw(Px, new Rectangle(ToX(footX) - 5, ToY(footY) - 1, 10, 3), Palette.Black * 0.38f);
        var pos = new Vector2(ToX(footX), ToY(footY - 1f - hop));
        var origin = new Vector2(sheet.FrameWidth / 2f, sheet.FrameHeight - 1f);
        sb.Draw(tex, pos, src, Color.White, angle, origin, 1f, SpriteEffects.None, 0f);
        var flash = corpse?.Flash ?? 0f;
        if (flash > 0f && sil is not null)
            sb.Draw(sil, pos, src, Color.White * Math.Clamp(flash / 0.12f, 0f, 1f), angle, origin, 1f, SpriteEffects.None, 0f);
    }

    /// <summary>White (or tinted) overlay on a standing body, same frame.</summary>
    public void DrawBodyFlash(SpriteBatch sb, string spriteId, Rectangle dest, Rectangle src, Color tint, Texture2D? customSilhouette = null)
    {
        if (customSilhouette is not null)
            sb.Draw(customSilhouette, dest, src, tint);
        else if (_sprites.TryGetCharacterSilhouette(spriteId, out var sil))
            sb.Draw(sil, dest, src, tint);
    }

    /// <summary>Where a held gun sits this frame: barrel pivot, shown angle and muzzle tip (drawn space).</summary>
    public readonly record struct GunPose(float X, float Y, float Angle, bool Flip, float TipX, float TipY);

    /// <summary>
    /// Gun held at <paramref name="pivotX"/>/<paramref name="pivotY"/> (shoulder, drawn space) aimed at
    /// <paramref name="angle"/>; slides back by recoil, muzzle climbs, swings in after a swap.
    /// The barrel line passes through the pivot, so bullets leave exactly from the drawn muzzle.
    /// </summary>
    public static GunPose Pose(Weapon w, float pivotX, float pivotY, float angle, float recoil, float climb, float swap)
    {
        var dirX = MathF.Cos(angle);
        var dirY = MathF.Sin(angle);
        var flip = dirX < 0f;
        var up = flip ? -1f : 1f;
        var swing = swap < 0.16f ? (1f - swap / 0.16f) * 1.1f : 0f;
        var shown = angle - (climb + swing) * up;
        var reach = w.HoldDistance - recoil;
        var gx = pivotX + dirX * reach;
        var gy = pivotY + dirY * reach;
        var barrel = w.MuzzleX - w.GripX + 1f;
        return new GunPose(gx, gy, shown, flip, gx + MathF.Cos(shown) * barrel, gy + MathF.Sin(shown) * barrel);
    }

    public void DrawGun(SpriteBatch sb, Weapon w, in GunPose pose)
    {
        if (string.IsNullOrEmpty(w.Sprite) || !_sprites.TryGet(w.Sprite, out var tex))
            return;
        var origin = pose.Flip
            ? new Vector2(w.GripX + 0.5f, tex.Height - w.MuzzleY - 0.5f)
            : new Vector2(w.GripX + 0.5f, w.MuzzleY + 0.5f);
        sb.Draw(tex, new Vector2(ToX(pose.X), ToY(pose.Y)), null, Color.White, pose.Angle, origin, 1f,
            pose.Flip ? SpriteEffects.FlipVertically : SpriteEffects.None, 0f);
    }

    public void DrawHole(SpriteBatch sb, WallHole h)
    {
        var s = (uint)h.Seed | 1u;
        Dot(sb, h.X, h.Y, Palette.Named("void"));
        var chip = (int)(Next(ref s) * 4f);
        var (ox, oy) = chip switch { 0 => (1, 0), 1 => (-1, 0), 2 => (0, 1), _ => (0, -1) };
        Dot(sb, h.X + ox, h.Y + oy, Palette.Named("ash") * 0.8f);
    }

    // ---- air layer (over actors, under lighting) -------------------------------------------

    public void DrawAir(SpriteBatch sb, CombatFx fx, Func<float, float, bool>? visibleAt = null)
    {
        foreach (ref readonly var p in fx.Particles.Items)
        {
            if (p.Resting || p.Kind == ParticleKind.Spark)
                continue;
            if (visibleAt is not null && !visibleAt(p.X, p.Y))
                continue;
            var x = p.X;
            var y = p.Y - p.Z;
            switch (p.Kind)
            {
                case ParticleKind.Smoke:
                case ParticleKind.Dust:
                {
                    var a = (1f - p.Age01) * (p.Kind == ParticleKind.Smoke ? 0.55f : 0.45f);
                    var size = Math.Max(1, (int)MathF.Round(p.Size));
                    var sx = ToX(x) - size / 2;
                    var sy = ToY(y) - size / 2;
                    sb.Draw(Px, new Rectangle(sx, sy, size, size), p.Color * a);
                    break;
                }
                case ParticleKind.Casing:
                    if (((int)(p.Spin * 20f) & 1) == 0)
                    {
                        Dot(sb, x, y, Palette.Named("brass"));
                        Dot(sb, x + 1, y, Palette.Named("brassdark"));
                    }
                    else
                    {
                        Dot(sb, x, y, Palette.Named("honey"));
                        Dot(sb, x, y + 1, Palette.Named("brass"));
                    }

                    break;
                case ParticleKind.Shell:
                    Dot(sb, x, y, Palette.Named("shirt"));
                    if (((int)(p.Spin * 16f) & 1) == 0)
                        Dot(sb, x + 1, y, Palette.Named("brass"));
                    else
                        Dot(sb, x, y + 1, Palette.Named("brass"));
                    break;
                case ParticleKind.Gore:
                    Dot(sb, x, y, p.Color);
                    if (p.Size >= 1.5f)
                        Dot(sb, x + 1, y, Palette.Named("oxblood"));
                    break;
                default:
                    Dot(sb, x, y, p.Color);
                    break;
            }
        }

        // Tumbling airborne severed limbs and chunky gibs draw cleanly above actors until they land!
        foreach (var limb in fx.Limbs)
        {
            if (!limb.Resting && (visibleAt is null || visibleAt(limb.X, limb.Y)))
                DrawSeveredLimb(sb, limb);
        }

        foreach (var gib in fx.Gibs)
        {
            if (!gib.Resting && (visibleAt is null || visibleAt(gib.X, gib.Y)))
                DrawGib(sb, gib);
        }
    }

    // ---- glow layer (after the lightmap: stays bright at night) ----------------------------

    /// <param name="playerMuzzle">The player's gun tip this frame: their flashes ride the recoiling barrel.</param>
    public void DrawGlow(
        SpriteBatch sb,
        CombatFx fx,
        IReadOnlyList<Projectile> projectiles,
        GunPose? playerMuzzle,
        Func<float, float, bool>? visibleAt = null)
    {
        foreach (var p in projectiles)
        {
            if (!p.Alive)
                continue;
            if (visibleAt is not null && !IsProjectileVisible(p, visibleAt))
                continue;
            DrawTracer(sb, p);
        }

        foreach (ref readonly var p in fx.Particles.Items)
        {
            if (p.Kind != ParticleKind.Spark || p.Resting)
                continue;
            if (visibleAt is not null && !visibleAt(p.X, p.Y))
                continue;
            var age = p.Age01;
            var color = age < 0.3f ? Palette.White
                : age < 0.6f ? Palette.Named("signalyellow")
                : age < 0.85f ? Palette.Named("amber")
                : Palette.Named("burntorange");
            var x = p.X;
            var y = p.Y - p.Z;
            Dot(sb, x, y, color);
            var speed = MathF.Sqrt(p.Vx * p.Vx + p.Vy * p.Vy + p.Vz * p.Vz);
            if (speed > 40f)
                Dot(sb, x - p.Vx * 0.012f, y - (p.Vy - p.Vz) * 0.012f, color * 0.6f);
        }

        foreach (var f in fx.Flashes)
        {
            if (!f.Enemy && playerMuzzle is { } m)
            {
                DrawFlash(sb, f with { X = m.TipX, Y = m.TipY, Angle = m.Angle });
            }
            else if (visibleAt is null || visibleAt(f.X, f.Y + 9f))
            {
                DrawFlash(sb, f);
            }
        }

        foreach (var sl in fx.Slashes)
        {
            if (visibleAt is null || visibleAt(sl.X, sl.Y))
                DrawSlash(sb, sl);
        }

        foreach (var ex in fx.Explosions)
        {
            if (visibleAt is null || IsExplosionVisible(ex, visibleAt))
                DrawExplosion(sb, ex);
        }
    }

    private static bool IsProjectileVisible(Projectile p, Func<float, float, bool> visibleAt)
    {
        if (visibleAt(p.X, p.Y))
            return true;
        var speed = p.Speed;
        if (speed < 1f)
            return false;
        var dx = p.Vx / speed;
        var dy = p.Vy / speed;
        var len = MathF.Min(p.Traveled + 2f, Math.Clamp(speed * 0.028f, 5f, 24f));
        return visibleAt(p.X - dx * len, p.Y - dy * len);
    }

    private static bool IsExplosionVisible(ExplosionFx ex, Func<float, float, bool> visibleAt)
    {
        if (visibleAt(ex.X, ex.Y))
            return true;
        var r = ex.Radius * 0.5f;
        return visibleAt(ex.X + r, ex.Y) || visibleAt(ex.X - r, ex.Y) ||
               visibleAt(ex.X, ex.Y + r) || visibleAt(ex.X, ex.Y - r);
    }

    private void DrawTracer(SpriteBatch sb, Projectile p)
    {
        var speed = p.Speed;
        if (speed < 1f)
            return;
        var dx = p.Vx / speed;
        var dy = p.Vy / speed;
        var hx = p.X;
        var hy = p.Y - p.Height;

        switch (p.Kind)
        {
            case ProjectileKind.Bolt:
            {
                // Fletched crossbow bolt: steel tip, dark wood shaft, crimson tail feather.
                Dot(sb, hx, hy, Palette.Named("chrome"));
                Dot(sb, hx - dx * 1f, hy - dy * 1f, Palette.Named("steelight"));
                for (var s = 2f; s <= 6f; s += 1f)
                    Dot(sb, hx - dx * s, hy - dy * s, Palette.Named("woodmid"));
                Dot(sb, hx - dx * 7f, hy - dy * 7f, Palette.Named("crimson"));
                Dot(sb, hx - dx * 7.5f - dy * 1f, hy - dy * 7.5f + dx * 1f, Palette.Named("paper") * 0.85f);
                Dot(sb, hx - dx * 7.5f + dy * 1f, hy - dy * 7.5f - dx * 1f, Palette.Named("paper") * 0.85f);
                return;
            }
            case ProjectileKind.Blade:
            {
                // Flying ballistic knife blade: gleaming steel tip + charcoal handle.
                Dot(sb, hx, hy, Palette.White);
                Dot(sb, hx - dx * 1f, hy - dy * 1f, Palette.Named("chrome"));
                Dot(sb, hx - dx * 2f, hy - dy * 2f, Palette.Named("steelight"));
                Dot(sb, hx - dx * 3f, hy - dy * 3f, Palette.Named("steel"));
                Dot(sb, hx - dx * 4.5f, hy - dy * 4.5f, Palette.Named("graphite"));
                Dot(sb, hx - dx * 5.5f, hy - dy * 5.5f, Palette.Named("coal"));
                return;
            }
            case ProjectileKind.Rocket:
            {
                // RPG-7 warhead + blazing exhaust flame.
                var px = -dy;
                var py = dx;
                Dot(sb, hx + dx * 1f, hy + dy * 1f, Palette.Named("olive"));
                Dot(sb, hx, hy, Palette.Named("pinedark"));
                Dot(sb, hx + px * 0.8f, hy + py * 0.8f, Palette.Named("olive"));
                Dot(sb, hx - px * 0.8f, hy - py * 0.8f, Palette.Named("pinedark"));
                Dot(sb, hx - dx * 1.5f, hy - dy * 1.5f, Palette.Named("steel"));
                Dot(sb, hx - dx * 3f, hy - dy * 3f, Palette.Named("graphite"));
                // Rocket thruster flame
                for (var s = 4f; s <= 11f; s += 0.7f)
                {
                    var t = (s - 4f) / 7f;
                    var c = t < 0.3f ? Palette.White
                        : t < 0.6f ? Palette.Named("signalyellow")
                        : Palette.Named("burntorange") * (1f - t * 0.5f);
                    Dot(sb, hx - dx * s, hy - dy * s, c);
                    if (t < 0.5f)
                    {
                        Dot(sb, hx - dx * s + px * 0.8f, hy - dy * s + py * 0.8f, Palette.Named("amber"));
                        Dot(sb, hx - dx * s - px * 0.8f, hy - dy * s - py * 0.8f, Palette.Named("amber"));
                    }
                }

                return;
            }
        }

        var len = MathF.Min(p.Traveled + 2f, Math.Clamp(speed * 0.028f, 5f, 24f)) * (p.Pellet ? 0.5f : 1f);
        var tail = Palette.Named("burntorange");
        var body = Palette.Named("amber");
        var neck = Palette.Named("lamplight");
        var head = Palette.White;

        for (var s = len; s >= 0f; s -= 0.5f)
        {
            var t = s / MathF.Max(1f, len);
            var c = t > 0.7f ? tail * 0.7f : t > 0.4f ? body : t > 0.12f ? neck : head;
            Dot(sb, hx - dx * s, hy - dy * s, c);
        }

        if (!p.Pellet)
        {
            // Fat hot head: one extra pixel across the line.
            Dot(sb, hx - dy * 0.6f, hy + dx * 0.6f, neck);
        }
    }

    private void DrawSlash(SpriteBatch sb, MeleeSlashFx sl)
    {
        var k = sl.Life / sl.MaxLife; // 1 -> 0
        var progress = 1f - k;
        var half = sl.ArcRad * 0.5f;
        var reach = sl.Reach * 0.78f;
        var ox = sl.X;
        var oy = sl.Y - sl.Height;
        var steps = 16;
        for (var i = 0; i <= steps; i++)
        {
            var u = i / (float)steps; // 0..1 across sweep
            // Sweep trails slightly behind the leading tip.
            if (u > progress * 1.35f + 0.15f)
                continue;
            var a = sl.Angle - half + sl.ArcRad * u;
            var c = MathF.Cos(a);
            var s = MathF.Sin(a);
            var alpha = k * (0.4f + 0.6f * u);
            Dot(sb, ox + c * reach, oy + s * reach, Palette.White * alpha);
            Dot(sb, ox + c * (reach - 1.5f), oy + s * (reach - 1.5f), Palette.Named("steelight") * alpha * 0.85f);
            Dot(sb, ox + c * (reach - 3f), oy + s * (reach - 3f), Palette.Named("fog") * alpha * 0.45f);
        }
    }

    private void DrawExplosion(SpriteBatch sb, ExplosionFx ex)
    {
        var k = ex.Life / ex.MaxLife; // 1 -> 0
        var progress = 1f - k;
        var cx = ex.X;
        var cy = ex.Y - ex.Height;

        // Expanding shockwave ring.
        var ringR = ex.Radius * (0.25f + 0.85f * MathF.Sqrt(progress));
        var ringColor = progress < 0.35f ? Palette.Named("signalyellow") * k : Palette.Named("amber") * (k * 0.8f);
        var ringSteps = Math.Max(16, (int)(ringR * 2.2f));
        for (var i = 0; i < ringSteps; i++)
        {
            var a = (i / (float)ringSteps) * MathF.Tau;
            Dot(sb, cx + MathF.Cos(a) * ringR, cy + MathF.Sin(a) * ringR * 0.68f, ringColor);
        }

        // Hot pixel fireball core (shrinks & cools over lifetime).
        if (k <= 0.15f)
            return;
        var fireR = ex.Radius * 0.58f * MathF.Sin(MathF.Min(1f, progress * 1.45f) * MathF.PI * 0.65f + 0.35f) * k;
        var step = fireR > 12f ? 2 : 1;
        for (var y = -(int)fireR; y <= (int)fireR; y += step)
        for (var x = -(int)fireR; x <= (int)fireR; x += step)
        {
            var d = MathF.Sqrt(x * x + (y * 1.35f) * (y * 1.35f)) / MathF.Max(1f, fireR);
            if (d > 1f)
                continue;
            var col = d < 0.32f && k > 0.55f ? Palette.White
                : d < 0.58f ? Palette.Named("signalyellow")
                : d < 0.82f ? Palette.Named("amber")
                : Palette.Named("burntorange");
            sb.Draw(Px, new Rectangle(ToX(cx + x), ToY(cy + y), step, step), col * Math.Clamp(k * 1.3f, 0f, 1f));
        }
    }

    private void DrawFlash(SpriteBatch sb, MuzzleFlash f)
    {
        var k = f.Life / f.MaxLife; // 1 → 0
        var big = k > 0.45f;
        var size = f.Size;
        var c = MathF.Cos(f.Angle);
        var s = MathF.Sin(f.Angle);
        var len = (big ? 6f : 3.5f) * size + 1f;
        var halfW = (big ? 2.2f : 1.2f) * MathF.Min(size, 1.6f);

        var outer = Palette.Named(big ? "amber" : "burntorange");
        var mid = Palette.Named(big ? "signalyellow" : "amber");
        var core = big ? Palette.White : Palette.Named("lamplight");

        // Pass 1: the whole cone in the outer color, pass 2: the hot middle, pass 3: the core.
        for (var pass = 0; pass < 3; pass++)
        {
            var color = pass == 0 ? outer : pass == 1 ? mid : core;
            var lenK = pass == 0 ? 1f : pass == 1 ? 0.7f : 0.38f;
            var wK = pass == 0 ? 1f : pass == 1 ? 0.65f : 0.35f;
            var l = len * lenK;
            for (var i = 0f; i <= l; i += 0.5f)
            {
                var t = i / MathF.Max(0.5f, l);
                var w = halfW * wK * MathF.Pow(1f - t, 0.7f) + (i < 1f ? 0.5f : 0f);
                for (var j = -w; j <= w; j += 0.5f)
                    Dot(sb, f.X + c * i - s * j, f.Y + s * i + c * j, color);
            }
        }

        if (!big)
            return;

        // Side flares, perpendicular to the barrel.
        var flare = Palette.Named("lamplight");
        var reach = 1.5f + size * 1.2f;
        for (var i = 1f; i <= reach; i += 0.5f)
        {
            Dot(sb, f.X + c * 1.5f - s * i, f.Y + s * 1.5f + c * i, flare);
            Dot(sb, f.X + c * 1.5f + s * i, f.Y + s * 1.5f - c * i, flare);
        }
    }

    // ---- screen-space (virtual pixels) -----------------------------------------------------

    public void DrawCrosshair(SpriteBatch sb, in CrosshairState st)
    {
        var x = st.X;
        var y = st.Y;
        var ink = Palette.Ink;

        if (!st.Armed)
        {
            Outlined(sb, x, y, 1, 1, Palette.White, ink);
            return;
        }

        if (!st.Drawn)
        {
            var dim = Palette.White * 0.75f;
            Outlined(sb, x, y, 1, 1, dim, ink * 0.6f);
            Outlined(sb, x - 4, y, 1, 1, dim, ink * 0.6f);
            Outlined(sb, x + 4, y, 1, 1, dim, ink * 0.6f);
            Outlined(sb, x, y - 4, 1, 1, dim, ink * 0.6f);
            Outlined(sb, x, y + 4, 1, 1, dim, ink * 0.6f);
            return;
        }

        var empty = st.Ammo <= 0 && !st.Reloading;
        var color = st.Reloading ? Palette.Fog : empty ? Palette.Named("signalred") : Palette.White;
        var g = Math.Clamp(st.Gap, 2, 24);
        const int tick = 3;
        Outlined(sb, x + g + 1, y, tick, 1, color, ink);
        Outlined(sb, x - g - tick, y, tick, 1, color, ink);
        Outlined(sb, x, y + g + 1, 1, tick, color, ink);
        Outlined(sb, x, y - g - tick, 1, tick, color, ink);
        Outlined(sb, x, y, 1, 1, color, ink);

        if (st.HitMarker > 0f)
        {
            var mark = st.HitKill ? Palette.Named("signalred")
                : st.HitCrit ? Palette.Named("signalyellow")
                : Palette.White;
            var d = 3 + (st.HitKill ? 2 : st.HitCrit ? 1 : 0) + (int)((1f - Math.Clamp(st.HitMarker / 0.2f, 0f, 1f)) * 2f);
            var span = st.HitCrit ? 3 : 2;
            for (var i = 0; i < span; i++)
            {
                var o = d + i;
                var c = st.HitCrit && st.HitKill && i == 0 ? Palette.Named("signalyellow") : mark;
                Pixel(sb, x + o, y + o, c);
                Pixel(sb, x - o, y + o, c);
                Pixel(sb, x + o, y - o, c);
                Pixel(sb, x - o, y - o, c);
            }
        }

        // Ammo gauge to the right of the reticle (hidden for melee weapons).
        if (st.MagazineSize > 0 || st.Reloading)
        {
            var gx = x + g + tick + 4;
            const int gaugeH = 11;
            sb.Draw(Px, new Rectangle(gx - 1, y - gaugeH / 2 - 1, 4, gaugeH + 2), ink * 0.85f);
            if (st.Reloading)
            {
                var fill = (int)MathF.Round(gaugeH * st.ReloadProgress);
                sb.Draw(Px, new Rectangle(gx, y + gaugeH / 2 + 1 - fill, 2, fill), Palette.Gold);
            }
            else if (st.MagazineSize > 0)
            {
                var frac = st.Ammo / (float)st.MagazineSize;
                var fill = st.Ammo > 0 ? Math.Max(1, (int)MathF.Round(gaugeH * frac)) : 0;
                var gaugeColor = frac <= 0.25f ? Palette.Named("signalred") : Palette.Named("lamplight");
                sb.Draw(Px, new Rectangle(gx, y + gaugeH / 2 + 1 - fill, 2, fill), gaugeColor);
            }
        }
    }

    /// <summary>Red pulse at the screen edges when the player is hurt.</summary>
    public void DrawHurtVignette(SpriteBatch sb, float amount, int width, int height)
    {
        if (amount <= 0f)
            return;
        var danger = Palette.Danger;
        const int bands = 7;
        for (var i = 0; i < bands; i++)
        {
            var a = amount * 0.45f * (1f - i / (float)bands);
            var c = danger * a;
            sb.Draw(Px, new Rectangle(i, i, width - i * 2, 1), c);
            sb.Draw(Px, new Rectangle(i, height - 1 - i, width - i * 2, 1), c);
            sb.Draw(Px, new Rectangle(i, i + 1, 1, height - i * 2 - 2), c);
            sb.Draw(Px, new Rectangle(width - 1 - i, i + 1, 1, height - i * 2 - 2), c);
        }
    }

    // ---- helpers ---------------------------------------------------------------------------

    public static int CorpseDir(Npc npc) => CorpseDir(npc.Id);

    public static int CorpseDir(string id) => (StableHash.Of(id) & 1) == 0 ? 1 : -1;

    private int ToX(float wx) => PixelSnap.ToScreen(wx, _camX);
    private int ToY(float wy) => PixelSnap.ToScreen(wy, _camY);

    private void Dot(SpriteBatch sb, float wx, float wy, Color c) =>
        sb.Draw(Px, new Rectangle(ToX(wx), ToY(wy), 1, 1), c);

    private void Pixel(SpriteBatch sb, int x, int y, Color c) =>
        sb.Draw(Px, new Rectangle(x, y, 1, 1), c);

    private void Outlined(SpriteBatch sb, int x, int y, int w, int h, Color fill, Color outline)
    {
        sb.Draw(Px, new Rectangle(x - 1, y - 1, w + 2, h + 2), outline);
        sb.Draw(Px, new Rectangle(x, y, w, h), fill);
    }

    /// <summary>xorshift → [0,1).</summary>
    private static float Next(ref uint s)
    {
        s ^= s << 13;
        s ^= s >> 17;
        s ^= s << 5;
        return (s & 0xFFFFFF) / (float)0x1000000;
    }
}
