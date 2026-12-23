using OpenSandbox2D.Audio;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Core;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Rendering.Fx;
using OpenSandbox2D.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Scenes;

/// <summary>
/// One map's gunplay, wired for <see cref="WorldScene"/>: simulation (<see cref="CombatSystem"/>),
/// feedback (<see cref="CombatFx"/>) and drawing (<see cref="CombatPainter"/>). The scene only calls
/// the per-frame hooks below, in order: PrepareMove → player moves → Simulate → (scene reads
/// <see cref="Events"/>) → FinishFrame.
/// </summary>
public sealed class WorldCombat : IDisposable
{
    private readonly CombatConfig _config;
    private readonly IReadOnlyDictionary<string, Weapon> _weapons;
    private readonly TileMap _map;
    private readonly SpriteFactory _sprites;
    private readonly CombatPainter _painter;
    private readonly List<LightDef> _lights = new();
    private float _stance;
    /// <summary>Clock for the wander of a long gun held one-handed.</summary>
    private float _sway;
    private float _aimX;
    private float _aimY;
    private bool _hasAim;
    private int _pointerX;
    private int _pointerY;

    public CombatSystem System { get; }
    public CombatFx Fx { get; }
    public CombatConfig Config => _config;
    public IReadOnlyList<CombatEvent> Events => System.Events;
    public bool Frozen => Fx.Frozen;
    /// <summary>Gun out: body faces the crosshair, camera leans, full reticle.</summary>
    public bool GunDrawn => (KeepGunDrawn || _stance > 0f) && System.Gun is not null;
    /// <summary>True in Arena matches so the fighter's weapon stays drawn and aimed at all times.</summary>
    public bool KeepGunDrawn { get; set; }
    public bool HasAim => _hasAim;
    public float AimX => _aimX;
    public float AimY => _aimY;
    public float CameraOffsetX => Fx.Camera.OffsetX;
    public float CameraOffsetY => Fx.Camera.OffsetY;
    /// <summary>Scene sets false while a menu, shop or table is open.</summary>
    public bool CrosshairVisible { get; set; } = true;

    public WorldCombat(
        CombatConfig config,
        IReadOnlyDictionary<string, Weapon> weapons,
        TileMap map,
        SpriteFactory sprites,
        ISfxSink? sfx)
    {
        _config = config;
        _weapons = weapons;
        _map = map;
        _sprites = sprites;
        var passThrough = new HashSet<string>(config.PassThroughTiles, StringComparer.OrdinalIgnoreCase);
        System = new CombatSystem(config, weapons, (tx, ty) =>
            map.IsBlocked(tx, ty) &&
            !(map.InBounds(tx, ty) && passThrough.Contains(TileColors.KeyForId(map.TileAt(tx, ty)) ?? "")));
        Fx = new CombatFx(weapons, config, sfx)
        {
            IsSolidWorld = (wx, wy) =>
            {
                var tx = (int)MathF.Floor(wx / map.TileSize);
                var ty = (int)MathF.Floor(wy / map.TileSize);
                if (map.IsBlocked(tx, ty))
                    return true;
                foreach (var box in map.SolidBoxes)
                {
                    if (wx >= box.X && wx <= box.X + box.W && wy >= box.Y && wy <= box.Y + box.H)
                        return true;
                }
                return false;
            }
        };
        _painter = new CombatPainter(sprites);
    }

    public void SelectSlot(int slot)
    {
        if (System.SelectSlot(slot))
            _stance = _config.HolsterDelay;
    }

    /// <summary>Equip from an outside source (hotbar). Null = unarmed.</summary>
    public void Equip(Weapon? weapon)
    {
        if (System.Equip(weapon) && weapon is not null)
            _stance = _config.HolsterDelay;
    }

    /// <summary>Keeps crosshair coordinates glued to the mouse even during brief hit-stop frames.</summary>
    public void UpdatePointer(in PlayerIntent intent)
    {
        _hasAim = intent.PointerActive;
        _aimX = intent.AimX;
        _aimY = intent.AimY;
        _pointerX = (int)MathF.Round(intent.PointerX);
        _pointerY = (int)MathF.Round(intent.PointerY);
    }

    /// <summary>Before the player moves: aim, stance, facing and speed for this frame.</summary>
    public (Facing? Look, float SpeedScale) PrepareMove(in PlayerIntent intent, Player player)
    {
        UpdatePointer(intent);

        var gun = System.Gun;
        if (gun is not null && ((intent.Fire && _hasAim) || intent.Reload))
            _stance = _config.HolsterDelay;
        if (!GunDrawn || !_hasAim)
            return (null, 1f);

        var (sx, sy) = Shoulder(player);
        var look = WalkAnim.FromDelta(_aimX - sx, _aimY - sy, player.Facing);
        var speed = intent.Fire ? gun!.Weapon.MoveSlow : 1f;
        return (look, speed);
    }

    public void Simulate(in PlayerIntent intent, Player player, IReadOnlyList<Npc> npcs, float dt)
    {
        System.UpdatePlayerGun(player, _map, _aimX, _aimY, intent.Fire && _hasAim, intent.Reload, dt);
        System.Step(dt, _map, npcs, player);
        _stance = MathF.Max(0f, _stance - dt);
    }

    /// <summary>NPC weapon shot. Ignored while a menu has the world paused.</summary>
    public void FireNpc(Npc npc, ShotRequest request) =>
        System.FireNpc(npc, request.TargetX, request.TargetY, _map, request.WeaponId);

    /// <summary>A cutscene's scripted kill (<see cref="CombatSystem.Execute"/>): effects play when the frame ticks.</summary>
    public bool Execute(Npc shooter, Npc target, string weaponId, HitZone zone) =>
        System.Execute(shooter, target, weaponId, _map, zone);

    /// <summary>
    /// A cutscene frame. Effects already in the air keep playing (blood settles, a body finishes falling); while
    /// <paramref name="bodies"/>, a scripted shot's victim is thrown and bleeds and the camera feels the shot.
    /// </summary>
    public void StepCutscene(float dt, Player player, IReadOnlyList<Npc> npcs, bool bodies)
    {
        if (bodies)
            System.StepBodies(dt, _map, npcs, player);
        Fx.Handle(System.Events);
        System.ClearEvents();
        var (sx, sy) = Shoulder(player);
        Fx.SetListener(sx, sy + _config.BulletHeight);
        Fx.Update(dt);
        Fx.UpdateProjectiles(System.Projectiles, dt);
        if (bodies)
            Fx.Camera.Update(dt, 0f, 0f);
    }

    /// <summary>After the scene has read <see cref="Events"/>: feed effects, advance them and the camera.</summary>
    public void FinishFrame(float dt, Player player)
    {
        Fx.Handle(System.Events);
        System.ClearEvents();
        UpdatePresentation(dt, player);
    }

    /// <summary>Hit-stop frames: only feedback timers and the camera run.</summary>
    public void UpdatePresentation(float dt, Player player)
    {
        _sway += dt;
        var (sx, sy) = Shoulder(player);
        Fx.SetListener(sx, sy + _config.BulletHeight);
        Fx.Update(dt);
        Fx.UpdateProjectiles(System.Projectiles, dt);

        float leanX = 0f, leanY = 0f;
        if (GunDrawn && _hasAim)
        {
            leanX = (_aimX - sx) * _config.LookAhead;
            leanY = (_aimY - sy) * _config.LookAhead;
            var len = MathF.Sqrt(leanX * leanX + leanY * leanY);
            if (len > _config.LookAheadMax)
            {
                leanX *= _config.LookAheadMax / len;
                leanY *= _config.LookAheadMax / len;
            }
        }

        Fx.Camera.Update(dt, leanX, leanY);
    }

    public void Dispose() => _painter.Dispose();

    public bool TryGetDamagedCharacter(
        string actorKey,
        string spriteId,
        BodyDamageState damage,
        out CharacterDef sheet,
        out Texture2D texture,
        out Texture2D? silhouette) =>
        _painter.Gore.TryGetDamagedCharacter(_sprites, actorKey, spriteId, damage, out sheet, out texture, out silhouette);

    public void Reset()
    {
        System.Reset();
        Fx.ResetTransient();
        _stance = 0f;
    }

    // ---- drawing ---------------------------------------------------------------------------

    public void SetCamera(float camX, float camY) => _painter.SetCamera(camX, camY);

    public void DrawGround(
        SpriteBatch sb, float camX, float camY, IEnumerable<Npc> npcs, Player? player = null,
        IEnumerable<BodyRef>? deadRemotes = null,
        Func<float, float, bool>? visibleAt = null)
    {
        _painter.SetCamera(camX, camY);
        var dead = npcs.Where(n => n.IsDead && !n.BeingCarried).Select(BodyRef.Of);
        if (player is { Health.IsDead: true })
            dead = dead.Append(BodyRef.Of(player, Fx.PlayerSpriteId));
        if (deadRemotes is not null)
            dead = dead.Concat(deadRemotes);
        _painter.DrawGround(sb, Fx, System.Projectiles, dead, visibleAt);
    }

    /// <summary>Adds corpses, held guns and bullet holes to the scene's Y-sort list.</summary>
    public void AddDrawables(
        List<(float SortY, Action Draw)> into,
        SpriteBatch sb,
        Player player,
        IEnumerable<Npc> npcs,
        bool playerOnly = false,
        Func<float, float, bool>? entityVisibleAt = null,
        Func<float, float, bool>? pointVisibleAt = null,
        Func<Npc, bool>? npcVisible = null)
    {
        // A bot's own rule (a teammate stays visible in the dark) wins over the plain position test.
        bool NpcShown(Npc n, float fx, float fy) =>
            npcVisible is not null ? npcVisible(n) : entityVisibleAt is null || entityVisibleAt(fx, fy);

        if (playerOnly)
        {
            if (!player.Health.IsDead && PlayerGunPose(player) is { } ownPose && System.Gun is { } ownGun)
            {
                var behind = MathF.Sin(ownPose.Angle) < -0.4f;
                var footY = player.Y + Player.BodyHeight;
                into.Add((footY + (behind ? -0.01f : 0.01f), () => _painter.DrawGun(sb, ownGun.Weapon, ownPose)));
            }
            return;
        }

        if (player.Health.IsDead)
        {
            // the player's body falls and stays down like anyone else's until the respawn
            var body = BodyRef.Of(player, Fx.PlayerSpriteId);
            var corpse = Fx.TryGetCorpse(CombatFx.PlayerBodyId, out var pc) ? pc : null;
            into.Add((player.Y + Player.BodyHeight - 4f, () => _painter.DrawCorpse(sb, body, corpse)));
        }
        else
        {
            Fx.ClearCorpse(CombatFx.PlayerBodyId);
        }

        foreach (var npc in npcs)
        {
            var footX = npc.X + Npc.BodyWidth / 2f;
            var footY = npc.Y + Npc.BodyHeight;
            if (npc.IsDead)
            {
                if (npc.BeingCarried || !NpcShown(npc, footX, footY))
                    continue;
                var corpse = Fx.TryGetCorpse(npc, out var c) ? c : null;
                into.Add((footY - 4f, () => _painter.DrawCorpse(sb, npc, corpse)));
                continue;
            }

            Fx.ClearCorpse(npc.Id);
            if (npc.BeingCarried || npc.IsProneAlive || !NpcShown(npc, footX, footY))
                continue;

            var npcWeaponId = npc.ArenaWeaponId ?? npc.CombatConfig?.WeaponId ?? _config.NpcWeapon;
            if ((!npc.IsArenaBot && (npc.Panic != PanicKind.Fight || !npc.Alerted)) || npc.WeaponHolstered || npc.BodyDamage.IsDisarmed ||
                (!_weapons.TryGetValue(npcWeaponId, out var npcGun) && !_weapons.TryGetValue(_config.NpcWeapon, out npcGun)))
                continue;
            var targetX = npc.AimTargetX ?? (player.X + Player.BodyWidth / 2f);
            var targetY = (npc.AimTargetY ?? (player.Y + Player.BodyHeight)) - _config.BulletHeight;
            var angle = MathF.Atan2(targetY - (footY - _config.BulletHeight), targetX - footX);
            var behind = MathF.Sin(angle) < -0.4f;
            var recoil = Fx.NpcRecoil(npc);
            var pose = CombatPainter.Pose(npcGun, footX, footY - _config.BulletHeight, angle, recoil,
                Weapon.DegToRad(npcGun.Climb) * (recoil / MathF.Max(1f, npcGun.Recoil)), 1f);
            into.Add((footY + (behind ? -0.01f : 0.01f), () => _painter.DrawGun(sb, npcGun, pose)));
        }

        if (PlayerGunPose(player) is { } playerPose && System.Gun is { } gun)
        {
            var behind = MathF.Sin(playerPose.Angle) < -0.4f;
            var footY = player.Y + Player.BodyHeight;
            into.Add((footY + (behind ? -0.01f : 0.01f), () => _painter.DrawGun(sb, gun.Weapon, playerPose)));
        }

        foreach (var hole in Fx.Holes)
        {
            var h = hole;
            if (pointVisibleAt is not null && !pointVisibleAt(h.X, h.SortY))
                continue;
            into.Add((h.SortY, () => _painter.DrawHole(sb, h)));
        }

        foreach (var wb in Fx.WallBloods)
        {
            var b = wb;
            if (pointVisibleAt is not null && !pointVisibleAt(b.X, b.SortY))
                continue;
            into.Add((b.SortY, () => _painter.DrawWallBlood(sb, b)));
        }
    }

    /// <summary>Another player's drawn gun (LAN), posed from their foot point toward their crosshair.</summary>
    /// <summary>A LAN player who died on their own machine: their body falls here too and stays until they respawn.</summary>
    public void AddRemoteCorpse(List<(float SortY, Action Draw)> into, SpriteBatch sb, BodyRef body)
    {
        Fx.EnsureCorpse(body.Id, body.FootX, body.FootY);
        var corpse = Fx.TryGetCorpse(body.Id, out var c) ? c : null;
        into.Add((body.FootY - 4f, () => _painter.DrawCorpse(sb, body, corpse)));
    }

    public void AddRemoteGun(List<(float SortY, Action Draw)> into, SpriteBatch sb, string weaponId, float footX, float footY, float aimX, float aimY)
    {
        if (!_weapons.TryGetValue(weaponId, out var weapon))
            return;
        var sy = footY - _config.BulletHeight;
        var angle = MathF.Atan2(aimY - sy, aimX - footX);
        var pose = CombatPainter.Pose(weapon, footX, sy, angle, 0f, 0f, 1f);
        var behind = MathF.Sin(angle) < -0.4f;
        into.Add((footY + (behind ? -0.01f : 0.01f), () => _painter.DrawGun(sb, weapon, pose)));
    }

    /// <summary>Hit flash over a standing body drawn at <paramref name="dest"/>.</summary>
    public void DrawBodyFlash(SpriteBatch sb, string spriteId, Rectangle dest, Rectangle src, Npc? npc, Texture2D? customSilhouette = null)
    {
        if (npc is not null)
        {
            var f = Fx.NpcFlash(npc);
            if (f > 0f)
                _painter.DrawBodyFlash(sb, spriteId, dest, src, Color.White * Math.Clamp(f / 0.09f, 0f, 1f), customSilhouette);
            return;
        }

        if (Fx.PlayerFlash > 0f)
            _painter.DrawBodyFlash(sb, spriteId, dest, src, Palette.Named("signalred") * Math.Clamp(Fx.PlayerFlash / 0.12f, 0f, 1f), customSilhouette);
        else if (System.PlayerInvulnerable > 0f && ((int)(System.PlayerInvulnerable * 14f) & 1) == 0)
            _painter.DrawBodyFlash(sb, spriteId, dest, src, Palette.White * 0.35f, customSilhouette);
    }

    public void DrawAir(SpriteBatch sb, Func<float, float, bool>? visibleAt = null) => _painter.DrawAir(sb, Fx, visibleAt);

    /// <summary>After the lightmap: tracers, flashes, sparks, and hurt vignette.</summary>
    public void DrawGlow(
        SpriteBatch sb,
        float camX,
        float camY,
        int viewWidth,
        int viewHeight,
        Player player,
        bool includeHurtVignette = true,
        Func<float, float, bool>? visibleAt = null)
    {
        _painter.SetCamera(camX, camY);
        _painter.DrawGlow(sb, Fx, System.Projectiles, PlayerGunPose(player), visibleAt);
        if (includeHurtVignette)
            _painter.DrawHurtVignette(sb, Fx.HurtVignette, viewWidth, viewHeight);
    }

    public void DrawHurtVignette(SpriteBatch sb, int viewWidth, int viewHeight) =>
        _painter.DrawHurtVignette(sb, Fx.HurtVignette, viewWidth, viewHeight);

    /// <summary>In-world crosshair reticle, drawn above the HUD during free-roam.</summary>
    public void DrawCrosshair(SpriteBatch sb, Player player)
    {
        if (CrosshairVisible && _hasAim)
            _painter.DrawCrosshair(sb, Crosshair(player));
    }

    public IReadOnlyList<LightDef> CollectLights()
    {
        _lights.Clear();
        Fx.CollectLights(_lights, System.Projectiles);
        return _lights;
    }

    private CrosshairState Crosshair(Player player)
    {
        var gun = System.Gun;
        if (gun is null)
            return new CrosshairState(_pointerX, _pointerY, false, false, 0, 0, 0, false, 0f, 0f, false);

        var (sx, sy) = Shoulder(player);
        var dx = _aimX - sx;
        var dy = _aimY - sy;
        var dist = MathF.Sqrt(dx * dx + dy * dy);
        var w = gun.Weapon;
        var dev = ShotSpread.MaxDeviation(gun.SpreadDegrees, w.PelletSpread, w.PelletCount);
        var gap = (int)MathF.Round(MathF.Tan(MathF.Min(dev, 1.2f)) * dist) + 1;
        return new CrosshairState(
            _pointerX,
            _pointerY,
            true,
            GunDrawn,
            w.IsMelee ? 3 : gap,
            w.IsMelee ? 1 : gun.Ammo,
            w.IsMelee ? 0 : w.MagazineSize,
            !w.IsMelee && gun.IsReloading,
            gun.ReloadProgress,
            Fx.HitMarker,
            Fx.HitMarkerKill,
            Fx.HitMarkerCrit);
    }

    private CombatPainter.GunPose? PlayerGunPose(Player player)
    {
        if (!GunDrawn || !_hasAim || System.Gun is not { } gun)
            return null;
        var (sx, sy) = Shoulder(player);
        var angle = MathF.Atan2(_aimY - sy, _aimX - sx);
        if (player.BodyDamage.IsOneArmed && gun.Weapon.TwoHanded)
        {
            // a long gun held in one hand wanders
            angle += MathF.Sin(_sway * 5.3f) * 0.07f + MathF.Sin(_sway * 8.9f) * 0.035f;
        }

        return CombatPainter.Pose(gun.Weapon, sx, sy, angle, Fx.GunRecoil, Fx.GunClimb, Fx.SwapTime);
    }

    /// <summary>Where the player's shots start (gamepad aim measures the crosshair from here).</summary>
    public (float X, float Y) ShoulderOf(Player player) => Shoulder(player);

    private (float X, float Y) Shoulder(Player player) =>
        (player.X + Player.BodyWidth / 2f, player.Y + Player.BodyHeight - _config.BulletHeight);
}
