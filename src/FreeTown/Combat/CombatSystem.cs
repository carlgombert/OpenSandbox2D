using FreeTown.Entities;
using FreeTown.World;

namespace FreeTown.Combat;

/// <summary>
/// Host-authoritative gunplay for one map: player guns, NPC shots, bullets, hits and knockback.
/// Pure (no MonoGame). Everything the player should see or hear comes out as <see cref="Events"/>.
/// </summary>
public sealed class CombatSystem
{
    private const float MinPelletSpeed = 90f;
    private const float KnockStopSpeed = 6f;

    private readonly CombatConfig _config;
    private readonly IReadOnlyDictionary<string, Weapon> _weapons;
    private readonly Func<int, int, bool> _blocksBullets;
    private readonly Dictionary<string, GunState> _guns = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Projectile> _projectiles = new();
    private readonly List<CombatEvent> _events = new();
    private readonly List<float> _angles = new();
    private readonly List<Knock> _knocks = new();
    private readonly Random _rng;
    private float _playerInvulnerable;
    private int _nextShotId;

    public IReadOnlyList<Projectile> Projectiles => _projectiles;
    public IReadOnlyList<CombatEvent> Events => _events;
    public CombatConfig Config => _config;
    /// <summary>The equipped gun, or null when unarmed.</summary>
    public GunState? Gun { get; private set; }
    public float PlayerInvulnerable => _playerInvulnerable;
    public float BulletHeight => _config.BulletHeight;

    /// <summary>
    /// False on a LAN guest: the host owns NPC health, so the guest's bullets report hits instead of dealing them.
    /// </summary>
    public bool AppliesNpcDamage { get; set; } = true;

    /// <summary>
    /// When true (Free Play), named cast characters can be killed instead of clamping at 1 HP.
    /// </summary>
    public bool AllowKillCast { get; set; }

    private bool CanKill(Npc npc) => npc.CanBeKilled || AllowKillCast;

    /// <summary>Other players' avatars on this map (LAN), refreshed by the scene every frame. Bullets stop on them.</summary>
    public List<RemoteBody> RemoteBodies { get; } = new();

    /// <summary>
    /// Small things on the ground a player's bullet can hit (chickens), refreshed by the scene every frame. A hit
    /// stops the bullet and raises <see cref="CombatEventKind.SoftTargetHit"/>; the scene decides what that does.
    /// </summary>
    public List<SoftTarget> SoftTargets { get; } = new();

    public CombatSystem(
        CombatConfig config,
        IReadOnlyDictionary<string, Weapon> weapons,
        Func<int, int, bool> blocksBullets,
        int seed = 7)
    {
        _config = config;
        _weapons = weapons;
        _blocksBullets = blocksBullets;
        _rng = new Random(seed);
        var first = config.Slots.FirstOrDefault(weapons.ContainsKey);
        if (first is not null)
            Gun = GunFor(weapons[first]);
    }

    /// <summary>Each weapon keeps its own magazine while holstered.</summary>
    public GunState GunFor(Weapon weapon)
    {
        if (!_guns.TryGetValue(weapon.Id, out var g))
        {
            g = new GunState(weapon);
            _guns[weapon.Id] = g;
        }

        return g;
    }

    /// <summary>Call after the presentation layer consumed <see cref="Events"/>.</summary>
    public void ClearEvents() => _events.Clear();

    /// <summary>Number-key weapon select (1-based, from combat.json slots). Returns true when the gun changed.</summary>
    public bool SelectSlot(int slot)
    {
        if (slot < 1 || slot > _config.Slots.Count || !_weapons.TryGetValue(_config.Slots[slot - 1], out var w))
            return false;
        return Equip(w);
    }

    /// <summary>Equip a weapon (null = unarmed). Swapping abandons a reload. Returns true when it changed.</summary>
    public bool Equip(Weapon? weapon)
    {
        var next = weapon is null ? null : GunFor(weapon);
        if (ReferenceEquals(next, Gun))
            return false;
        Gun?.CancelReload();
        Gun = next;
        if (next is not null)
            _events.Add(new CombatEvent { Kind = CombatEventKind.WeaponSwitched, WeaponId = next.Weapon.Id, FromPlayer = true });
        return true;
    }

    /// <summary>
    /// Trigger, reload and firing for the local player. <paramref name="aimX"/>/<paramref name="aimY"/>
    /// are where the crosshair sits in drawn world space.
    /// </summary>
    public GunTick UpdatePlayerGun(
        Player player,
        TileMap map,
        float aimX,
        float aimY,
        bool trigger,
        bool reload,
        float dt)
    {
        var gun = Gun;
        if (gun is null)
            return GunTick.None;
        var spread = gun.SpreadDegrees;
        var tick = gun.Update(dt, trigger, reload);
        var footX = player.X + Player.BodyWidth / 2f;
        var footY = player.Y + Player.BodyHeight;

        if ((tick & GunTick.Fired) != 0 &&
            TryAimDirection(footX, footY - _config.BulletHeight, aimX, aimY, out var dirX, out var dirY))
        {
            Fire(footX, footY, dirX, dirY, gun.Weapon, spread, player.PlayerId, null, map, hasAim: true, aimX: aimX, aimY: aimY);
            if (gun.Weapon.SelfPush > 0f)
                player.Push(map, -dirX * gun.Weapon.SelfPush, -dirY * gun.Weapon.SelfPush);
        }

        if ((tick & GunTick.DryFire) != 0)
            _events.Add(PlayerGunEvent(CombatEventKind.DryFire, footX, footY, gun.Weapon.Id));
        if ((tick & GunTick.ReloadStarted) != 0)
            _events.Add(PlayerGunEvent(CombatEventKind.ReloadStarted, footX, footY, gun.Weapon.Id));
        if ((tick & GunTick.ReloadFinished) != 0)
            _events.Add(PlayerGunEvent(CombatEventKind.ReloadFinished, footX, footY, gun.Weapon.Id));
        return tick;
    }

    /// <summary>An NPC fires its equipped weapon (or default sidearm) at a ground point.</summary>
    public void FireNpc(Npc npc, float targetX, float targetY, TileMap map, string? weaponId = null)
    {
        var chosenId = string.IsNullOrWhiteSpace(weaponId) ? _config.NpcWeapon : weaponId;
        if (npc.IsDead || (!_weapons.TryGetValue(chosenId, out var weapon) && !_weapons.TryGetValue(_config.NpcWeapon, out weapon)))
            return;
        var footX = npc.X + Npc.BodyWidth / 2f;
        var footY = npc.Y + Npc.BodyHeight;
        var dx = targetX - footX;
        var dy = targetY - footY;
        var len = MathF.Sqrt(dx * dx + dy * dy);
        if (len < 0.001f)
            return;
        Fire(footX, footY, dx / len, dy / len, weapon, weapon.SpreadMin, -1, npc, map);
    }

    /// <summary>
    /// A scripted kill (a cutscene's shot, never the player's): <paramref name="shooter"/> really fires
    /// <paramref name="weaponId"/> at <paramref name="target"/>, muzzle flash, sound, pellets and all (the pellets
    /// are harmless and end in the victim), and the target dies whoever they are (story protection does not apply:
    /// the script decided). The struck <paramref name="zone"/> is torn off and flies (a head spins away, the neck
    /// spurts), and the body is thrown back, exactly as a gameplay dismemberment plays.
    /// </summary>
    public bool Execute(Npc shooter, Npc target, string weaponId, TileMap map, HitZone zone = HitZone.Head)
    {
        if (target.IsDead || !_weapons.TryGetValue(weaponId, out var weapon))
            return false;
        var footX = shooter.X + Npc.BodyWidth / 2f;
        var footY = shooter.Y + Npc.BodyHeight;
        var tx = target.X + Npc.BodyWidth / 2f;
        var tFoot = target.Y + Npc.BodyHeight;
        if (!TryAimDirection(footX, footY, tx, tFoot, out var dirX, out var dirY))
            (dirX, dirY) = (0f, 1f);
        Fire(footX, footY, dirX, dirY, weapon, weapon.SpreadMin, -1, shooter, map,
            hasAim: true, aimX: tx, aimY: tFoot - 19f, harmless: true, stopAtNpcId: target.Id);

        var (spriteX, spriteY, height) = zone switch
        {
            HitZone.Head => (8, 4, 19f),
            HitZone.LeftArm => (4, 12, 11f),
            HitZone.RightArm => (12, 12, 11f),
            HitZone.LeftLeg => (6, 20, 4f),
            HitZone.RightLeg => (10, 20, 4f),
            _ => (8, 13, 10f)
        };
        var damage = Math.Max(weapon.Damage * Math.Max(1, weapon.PelletCount), target.Health.Current);
        target.Health.Damage(target.Health.Current);
        target.BodyDamage.TimeSinceDeath = 0f;
        target.BodyDamage.RecordHit(zone, damage, (byte)spriteX, (byte)spriteY, 3, (byte)_rng.Next(256), 0f, 0f);
        var severed = zone switch
        {
            HitZone.Head => DismemberedParts.Head,
            HitZone.LeftArm => DismemberedParts.LeftArm,
            HitZone.RightArm => DismemberedParts.RightArm,
            HitZone.LeftLeg => DismemberedParts.LeftLeg,
            HitZone.RightLeg => DismemberedParts.RightLeg,
            _ => DismemberedParts.TorsoShredded
        };
        if (!target.BodyDamage.Sever(severed))
            severed = DismemberedParts.None;
        var push = weapon.Knockback * _config.DeathKnockbackScale * 1.25f;
        AddKnock(target, dirX * push, dirY * push);
        _events.Add(new CombatEvent
        {
            Kind = CombatEventKind.NpcKilled,
            X = tx,
            Y = tFoot - 1f,
            Height = height,
            DirX = dirX,
            DirY = dirY,
            WeaponId = weapon.Id,
            Npc = target,
            OwnerPlayerId = -1,
            Damage = damage,
            HitZone = zone,
            Severed = severed,
            HeadPopped = false,          // torn off whole, so the head flies instead of turning to mist
            Critical = true,
            SpriteHitX = (byte)spriteX,
            SpriteHitY = (byte)spriteY,
            WoundSeverity = 3
        });
        return true;
    }

    /// <summary>LAN: replay another player's shot from their foot point. Owner is their simulation id.</summary>
    public void FireRemote(int ownerSimId, float footX, float footY, float dirX, float dirY, string weaponId, TileMap map)
    {
        if (!_weapons.TryGetValue(weaponId, out var weapon))
            return;
        var len = MathF.Sqrt(dirX * dirX + dirY * dirY);
        if (len < 0.001f)
            return;
        Fire(footX, footY, dirX / len, dirY / len, weapon, weapon.SpreadMin, ownerSimId, null, map);
    }

    /// <summary>LAN host: a guest's bullet struck <paramref name="npc"/>. Same damage rule as a local hit.</summary>
    public void ApplyNpcHit(Npc npc, int damage, float knockback, float dirX, float dirY, string weaponId, int ownerSimId)
    {
        if (npc.IsDead)
            return;
        var canKill = CanKill(npc);
        var w = _weapons.TryGetValue(weaponId, out var weapon) ? weapon : null;
        npc.Health.Damage(damage, minHealth: canKill ? 0 : 1);
        var killed = npc.IsDead;
        if (killed)
            npc.BodyDamage.TimeSinceDeath = 0f;
        if (canKill && npc.Health.Max >= 20)
        {
            var sev = (byte)(damage >= 42 ? 3 : damage >= 20 ? 2 : 1);
            npc.BodyDamage.RecordHit(HitZone.Torso, damage, 8, 13, sev, (byte)_rng.Next(256),
                bleedRate: 0f, bleedDuration: 0f);
            if (killed && w is { GorePower: >= 1.65f })
                npc.BodyDamage.Sever(DismemberedParts.TorsoShredded);
        }
        var push = knockback * (killed ? _config.DeathKnockbackScale : 1f);
        AddKnock(npc, dirX * push, dirY * push);
        var box = Hurtbox.ForNpc(npc, _config.BulletHeight);
        _events.Add(new CombatEvent
        {
            Kind = killed ? CombatEventKind.NpcKilled : CombatEventKind.NpcHit,
            X = box.CenterX,
            Y = box.CenterY,
            Height = _config.BulletHeight,
            DirX = dirX,
            DirY = dirY,
            WeaponId = weaponId,
            Npc = npc,
            Damage = damage,
            OwnerPlayerId = ownerSimId,
            Remote = true,
            HitZone = HitZone.Torso,
            SpriteHitX = 8,
            SpriteHitY = 13,
            WoundSeverity = (byte)(damage >= 42 ? 3 : damage >= 20 ? 2 : 1)
        });
    }

    /// <summary>A cutscene's frame after a scripted shot: bodies fly and bleed, nothing else moves.</summary>
    public void StepBodies(float dt, TileMap map, IReadOnlyList<Npc> npcs, Player player)
    {
        StepKnocks(dt, map, player);
        StepBleeding(dt, npcs, player);
        StepProjectiles(dt, map, npcs, player);
    }

    private void StepProjectiles(float dt, TileMap map, IReadOnlyList<Npc> npcs, Player player)
    {
        for (var i = _projectiles.Count - 1; i >= 0; i--)
        {
            var p = _projectiles[i];
            if (p.Alive)
            {
                p.Step(dt);
                Resolve(p, map, npcs, player);
            }

            if (!p.Alive)
                _projectiles.RemoveAt(i);
        }
    }

    public void Step(float dt, TileMap map, IReadOnlyList<Npc> npcs, Player player)
    {
        _playerInvulnerable = MathF.Max(0f, _playerInvulnerable - dt);
        StepKnocks(dt, map, player);
        StepBleeding(dt, npcs, player);
        StepProjectiles(dt, map, npcs, player);
    }

    /// <summary>Respawn: clear the air, refill every magazine.</summary>
    public void Reset()
    {
        _projectiles.Clear();
        _knocks.Clear();
        _playerInvulnerable = 0f;
        foreach (var g in _guns.Values)
            g.Refill();
        _events.Clear();
    }

    public static bool TryAimDirection(float fromX, float fromY, float toX, float toY, out float dirX, out float dirY)
    {
        var dx = toX - fromX;
        var dy = toY - fromY;
        var len = MathF.Sqrt(dx * dx + dy * dy);
        if (len < 0.5f)
        {
            dirX = dirY = 0f;
            return false;
        }

        dirX = dx / len;
        dirY = dy / len;
        return true;
    }

    private void Fire(
        float footX,
        float footY,
        float dirX,
        float dirY,
        Weapon weapon,
        float spreadDegrees,
        int ownerPlayerId,
        Npc? shooter,
        TileMap map,
        bool hasAim = false,
        float aimX = 0f,
        float aimY = 0f,
        bool harmless = false,
        string? stopAtNpcId = null)
    {
        var reach = weapon.HoldDistance + weapon.MuzzleLength;
        var muzzleX = footX + dirX * reach;
        var muzzleY = footY + dirY * reach;
        var fromPlayer = IsLocalOwner(ownerPlayerId);
        var shotId = ++_nextShotId;

        _events.Add(new CombatEvent
        {
            Kind = CombatEventKind.Shot,
            X = muzzleX,
            Y = muzzleY,
            Height = _config.BulletHeight,
            DirX = dirX,
            DirY = dirY,
            WeaponId = weapon.Id,
            FromPlayer = fromPlayer,
            Npc = shooter,
            OwnerPlayerId = ownerPlayerId,
            Remote = Net.NetProtocol.IsRemoteSimId(ownerPlayerId)
        });

        // Gun barrel poking through a wall: the shot hits the wall right there.
        if (FirstWall(map, footX, footY, muzzleX, muzzleY, out var wt, out var wnx, out var wny, out var tileId))
        {
            AddWallImpact(footX + (muzzleX - footX) * wt, footY + (muzzleY - footY) * wt, dirX, dirY, wnx, wny, tileId, weapon.Id, ownerPlayerId);
            return;
        }

        _angles.Clear();
        var baseAngle = MathF.Atan2(dirY, dirX);
        var aimDist = hasAim ? MathF.Sqrt((aimX - footX) * (aimX - footX) + (aimY - (footY - _config.BulletHeight)) * (aimY - (footY - _config.BulletHeight))) : 0f;
        ShotSpread.Angles(baseAngle, spreadDegrees, weapon.PelletCount, weapon.PelletSpread, _rng, _angles);
        foreach (var angle in _angles)
        {
            var speed = weapon.ProjectileSpeed * (1f + ((float)_rng.NextDouble() * 2f - 1f) * weapon.SpeedJitter);
            var pAimX = aimX;
            var pAimY = aimY;
            if (hasAim && weapon.PelletCount > 1)
            {
                // Scatter each pellet's vertical/lateral aim around the crosshair so buckshot hits across nearby body parts.
                var jitter = MathF.Min(10f, MathF.Max(2.5f, aimDist * MathF.Tan(Weapon.DegToRad(weapon.PelletSpread * 0.25f))));
                pAimX = aimX + ((float)_rng.NextDouble() * 2f - 1f) * jitter;
                pAimY = aimY + ((float)_rng.NextDouble() * 2f - 1f) * jitter;
            }

            _projectiles.Add(new Projectile(
                muzzleX,
                muzzleY,
                MathF.Cos(angle) * speed,
                MathF.Sin(angle) * speed,
                weapon.Damage,
                ownerPlayerId)
            {
                OwnerNpcId = shooter?.Id,
                WeaponId = weapon.Id,
                Height = _config.BulletHeight,
                Range = weapon.Range,
                Drag = weapon.Drag,
                Knockback = weapon.Knockback,
                Pellet = weapon.PelletCount > 1,
                FromAlly = shooter is { IsMissionAlly: true },
                Harmless = harmless,
                StopAtNpcId = stopAtNpcId,
                HasAimPoint = hasAim,
                AimX = pAimX,
                AimY = pAimY,
                ShotId = shotId
            });
        }
    }

    private void Resolve(Projectile p, TileMap map, IReadOnlyList<Npc> npcs, Player player)
    {
        if (p.X < -32 || p.Y < -32 || p.X > map.PixelWidth + 32 || p.Y > map.PixelHeight + 32)
        {
            p.Alive = false;
            return;
        }

        var bestT = float.MaxValue;
        var hitKind = 0; // 1 wall, 2 npc, 3 player, 4 remote player, 5 soft target
        Npc? hitNpc = null;
        var hitBody = default(RemoteBody);
        var hitSoft = default(SoftTarget);
        int nx = 0, ny = 0, tileId = -1;

        if (FirstWall(map, p.PrevX, p.PrevY, p.X, p.Y, out var wt, out var wnx, out var wny, out var wTile))
        {
            bestT = wt;
            hitKind = 1;
            nx = wnx;
            ny = wny;
            tileId = wTile;
        }

        // a scripted shot's pellets end in its victim's body
        if (p.StopAtNpcId is { } stopId)
        {
            foreach (var npc in npcs)
            {
                if (!string.Equals(npc.Id, stopId, StringComparison.OrdinalIgnoreCase))
                    continue;
                var box = Hurtbox.ForNpc(npc, p.Height);
                if (BulletSweep.SegmentAabb(p.PrevX, p.PrevY, p.X, p.Y, box.X, box.Y, box.W, box.H, out var t, out _, out _) && t < bestT)
                {
                    p.Alive = false;
                    return;
                }
            }
        }

        if ((p.FromPlayer || p.FromAlly) && !p.Harmless)
        {
            foreach (var npc in npcs)
            {
                // Allow remaining pellets of a killing blast (or rapid fire within 0.22s of collapse) to tear into the falling body.
                var fallingCorpse = npc.IsDead && p.Pellet && npc.BodyDamage.TimeSinceDeath <= 0.22f && CanKill(npc);
                if ((npc.IsDead && !fallingCorpse) || npc.IsMissionAlly || (p.FromAlly && !npc.IsMissionEnemy))
                    continue;
                var box = Hurtbox.ForNpc(npc, p.Height);
                if (BulletSweep.SegmentAabb(p.PrevX, p.PrevY, p.X, p.Y, box.X, box.Y, box.W, box.H, out var t, out _, out _) &&
                    t < bestT)
                {
                    bestT = t;
                    hitKind = 2;
                    hitNpc = npc;
                }
            }
        }

        // Anyone's bullet but your own can hit you: NPC shots, and other players' replayed shots (LAN).
        if (p.OwnerPlayerId != player.PlayerId && !p.FromAlly && !p.Harmless)
        {
            if (_playerInvulnerable <= 0f && !player.Health.IsDead)
            {
                var box = Hurtbox.ForPlayer(player, p.Height);
                if (BulletSweep.SegmentAabb(p.PrevX, p.PrevY, p.X, p.Y, box.X, box.Y, box.W, box.H, out var t, out _, out _) &&
                    t < bestT)
                {
                    bestT = t;
                    hitKind = 3;
                }
            }

            // Enemy gunfire can also hit mission VIP allies (e.g. Peter during #PROTECTPETER).
            // Players' bullets (a LAN partner's included) never do: the NPC loop above skips allies for them.
            foreach (var npc in npcs)
            {
                if (p.FromPlayer || npc.IsDead || !npc.IsMissionAlly)
                    continue;
                var box = Hurtbox.ForNpc(npc, p.Height);
                if (BulletSweep.SegmentAabb(p.PrevX, p.PrevY, p.X, p.Y, box.X, box.Y, box.W, box.H, out var t, out _, out _) &&
                    t < bestT)
                {
                    bestT = t;
                    hitKind = 2;
                    hitNpc = npc;
                }
            }
        }

        if (p.FromPlayer && !p.Harmless)
        {
            foreach (var soft in SoftTargets)
            {
                if (BulletSweep.SegmentAabb(p.PrevX, p.PrevY, p.X, p.Y, soft.X, soft.Y, soft.W, soft.H, out var t, out _, out _) &&
                    t < bestT)
                {
                    bestT = t;
                    hitKind = 5;
                    hitSoft = soft;
                }
            }
        }

        foreach (var body in RemoteBodies)
        {
            if (body.SimId == p.OwnerPlayerId || p.FromAlly)
                continue;
            var box = Hurtbox.ForPlayerFoot(body.FootX, body.FootY, p.Height);
            if (BulletSweep.SegmentAabb(p.PrevX, p.PrevY, p.X, p.Y, box.X, box.Y, box.W, box.H, out var t, out _, out _) &&
                t < bestT)
            {
                bestT = t;
                hitKind = 4;
                hitBody = body;
            }
        }

        var speed = p.Speed;
        var dirX = speed > 0.001f ? p.Vx / speed : 0f;
        var dirY = speed > 0.001f ? p.Vy / speed : 0f;

        if (hitKind != 0)
        {
            var hx = p.PrevX + (p.X - p.PrevX) * bestT;
            var hy = p.PrevY + (p.Y - p.PrevY) * bestT;
            p.X = hx;
            p.Y = hy;
            p.Alive = false;
            switch (hitKind)
            {
                case 1:
                    AddWallImpact(hx, hy, dirX, dirY, nx, ny, tileId, p.WeaponId, p.OwnerPlayerId);
                    break;
                case 2:
                    HitNpc(hitNpc!, p, hx, hy, dirX, dirY);
                    break;
                case 3:
                    HitPlayer(player, p, hx, hy, dirX, dirY);
                    break;
                case 4:
                    _events.Add(new CombatEvent
                    {
                        Kind = CombatEventKind.RemotePlayerHit,
                        X = hx,
                        Y = hy,
                        Height = p.Height,
                        DirX = dirX,
                        DirY = dirY,
                        WeaponId = p.WeaponId,
                        FromPlayer = p.FromLocalPlayer,
                        Damage = p.Damage,
                        OwnerPlayerId = p.OwnerPlayerId,
                        Remote = p.IsRemote,
                        TileId = hitBody.SimId
                    });
                    break;
                case 5:
                    _events.Add(new CombatEvent
                    {
                        Kind = CombatEventKind.SoftTargetHit,
                        X = hx,
                        Y = hy,
                        Height = p.Height,
                        DirX = dirX,
                        DirY = dirY,
                        WeaponId = p.WeaponId,
                        FromPlayer = p.FromLocalPlayer,
                        OwnerPlayerId = p.OwnerPlayerId,
                        Remote = p.IsRemote,
                        TargetId = hitSoft.Id
                    });
                    break;
            }

            return;
        }

        if (p.Traveled >= p.Range || (p.Drag > 0f && speed < MinPelletSpeed))
        {
            p.Alive = false;
            _events.Add(new CombatEvent
            {
                Kind = CombatEventKind.Fizzle,
                X = p.X,
                Y = p.Y,
                Height = p.Height,
                DirX = dirX,
                DirY = dirY,
                WeaponId = p.WeaponId,
                FromPlayer = p.FromLocalPlayer,
                OwnerPlayerId = p.OwnerPlayerId,
                Remote = p.IsRemote
            });
        }
    }

    private void HitNpc(Npc npc, Projectile p, float x, float y, float dirX, float dirY)
    {
        // Only the NPCs' owner deals damage: the host for its own bullets. A guest's hit is reported to the host;
        // a replayed remote bullet is just a show (its owner already reported it).
        var postMortem = npc.IsDead;
        var deals = AppliesNpcDamage && !p.IsRemote;
        var canKill = CanKill(npc);
        var weapon = _weapons.TryGetValue(p.WeaponId, out var w) ? w : null;
        var box = Hurtbox.ForNpc(npc, p.Height);
        var centerX = npc.X + Npc.BodyWidth / 2f;
        var footY = npc.Y + Npc.BodyHeight;

        var loc = HitLocation.Resolve(
            p.PrevX, p.PrevY, dirX, dirY, p.Height,
            p.HasAimPoint, p.AimX, p.AimY,
            centerX, footY, box, npc.Facing, npc.BodyDamage.Severed);

        var result = DamageModel.Evaluate(
            p.Damage, loc.Zone, p.Traveled, weapon,
            npc.Health.Current, npc.Health.Max, npc.Armor,
            npc.BodyDamage, isPlayerTarget: false, canKill: canKill,
            postMortem: postMortem, rng: _rng);

        var newlySevered = DismemberedParts.None;
        if (deals)
        {
            if (!postMortem)
            {
                npc.Health.Damage(result.Damage, minHealth: canKill ? 0 : 1);
                if (npc.IsDead)
                    npc.BodyDamage.TimeSinceDeath = 0f;
            }

            if (canKill)
            {
                npc.BodyDamage.RecordHit(
                    result.Zone, result.Damage, loc.SpriteX, loc.SpriteY, result.WoundSeverity,
                    (byte)_rng.Next(256), result.BleedRate, result.BleedDuration);

                if (result.NewlySevered != DismemberedParts.None && npc.BodyDamage.Sever(result.NewlySevered))
                    newlySevered = result.NewlySevered;

                // Losing a leg is catastrophic when already severely wounded; push into lethal shock/collapse.
                if (!postMortem && !npc.IsDead &&
                    (newlySevered & (DismemberedParts.LeftLeg | DismemberedParts.RightLeg)) != 0 &&
                    npc.Health.Current <= npc.Health.Max / 3)
                {
                    npc.Health.Damage(npc.Health.Current);
                    npc.BodyDamage.TimeSinceDeath = 0f;
                }
            }

            var pushScale = (npc.IsDead ? _config.DeathKnockbackScale : 1f) *
                            (newlySevered != DismemberedParts.None ? 1.25f : result.Critical ? 1.15f : 1f);
            var push = p.Knockback * pushScale;
            AddKnock(npc, dirX * push, dirY * push);
        }

        var killed = deals && !postMortem && npc.IsDead;
        var hitHeight = Math.Clamp(footY - loc.DrawHitY, 2f, 22f);
        _events.Add(new CombatEvent
        {
            Kind = killed ? CombatEventKind.NpcKilled : CombatEventKind.NpcHit,
            X = x,
            Y = y,
            Height = hitHeight,
            DirX = dirX,
            DirY = dirY,
            WeaponId = p.WeaponId,
            Npc = npc,
            FromPlayer = p.FromLocalPlayer,
            // A replayed remote bullet is only a show: zero damage marks it so nobody acts on it twice.
            Damage = p.IsRemote || postMortem ? 0 : result.Damage,
            OwnerPlayerId = p.OwnerPlayerId,
            Remote = p.IsRemote,
            HitZone = result.Zone,
            Severed = newlySevered,
            HeadPopped = result.HeadPopped,
            Critical = result.Critical,
            SpriteHitX = loc.SpriteX,
            SpriteHitY = loc.SpriteY,
            WoundSeverity = result.WoundSeverity,
            PostMortem = postMortem
        });
    }

    private void HitPlayer(Player player, Projectile p, float x, float y, float dirX, float dirY)
    {
        var weapon = _weapons.TryGetValue(p.WeaponId, out var w) ? w : null;
        var box = Hurtbox.ForPlayer(player, p.Height);
        var centerX = player.X + Player.BodyWidth / 2f;
        var footY = player.Y + Player.BodyHeight;

        var loc = HitLocation.Resolve(
            p.PrevX, p.PrevY, dirX, dirY, p.Height,
            false, 0f, 0f,
            centerX, footY, box, player.Facing, player.BodyDamage.Severed);

        var result = DamageModel.Evaluate(
            p.Damage, loc.Zone, p.Traveled, weapon,
            player.Health.Current, player.Health.Max, targetArmor: 0f,
            player.BodyDamage, isPlayerTarget: true, canKill: false,
            postMortem: false, rng: _rng);

        player.Health.Damage(result.Damage);
        if (player.Health.Max >= 20)
        {
            player.BodyDamage.RecordHit(
                result.Zone, result.Damage, loc.SpriteX, loc.SpriteY, result.WoundSeverity,
                (byte)_rng.Next(256), result.BleedRate, result.BleedDuration);
        }

        _playerInvulnerable = _config.PlayerInvulnerable;
        AddKnock(null, dirX * _config.PlayerHitKnockback, dirY * _config.PlayerHitKnockback);
        var hitHeight = Math.Clamp(footY - loc.DrawHitY, 2f, 22f);
        _events.Add(new CombatEvent
        {
            Kind = player.Health.IsDead ? CombatEventKind.PlayerKilled : CombatEventKind.PlayerHit,
            X = x,
            Y = y,
            Height = hitHeight,
            DirX = dirX,
            DirY = dirY,
            WeaponId = p.WeaponId,
            FromPlayer = false,
            Damage = result.Damage,
            OwnerPlayerId = p.OwnerPlayerId,
            Remote = p.IsRemote,
            HitZone = result.Zone,
            SpriteHitX = loc.SpriteX,
            SpriteHitY = loc.SpriteY,
            WoundSeverity = result.WoundSeverity
        });
    }

    private void StepBleeding(float dt, IReadOnlyList<Npc> npcs, Player player)
    {
        foreach (var npc in npcs)
        {
            if (npc.IsDead)
            {
                npc.BodyDamage.TimeSinceDeath += dt;
                continue;
            }

            if (!npc.BodyDamage.IsBleeding)
                continue;

            npc.BodyDamage.TickBleed(dt, out var dmg, out var drip);
            var cx = npc.X + Npc.BodyWidth / 2f;
            var cy = npc.Y + Npc.BodyHeight;

            if (drip)
            {
                _events.Add(new CombatEvent
                {
                    Kind = CombatEventKind.BleedDrip,
                    X = cx,
                    Y = cy,
                    Height = 8f,
                    Npc = npc
                });
            }

            if (dmg > 0 && AppliesNpcDamage)
            {
                npc.Health.Damage(dmg, minHealth: CanKill(npc) ? 0 : 1);
                if (npc.IsDead)
                {
                    npc.BodyDamage.TimeSinceDeath = 0f;
                    _events.Add(new CombatEvent
                    {
                        Kind = CombatEventKind.NpcKilled,
                        X = cx,
                        Y = cy,
                        Height = _config.BulletHeight,
                        Npc = npc,
                        Damage = dmg,
                        FromPlayer = true,
                        OwnerPlayerId = player.PlayerId
                    });
                }
            }
        }

        if (!player.Health.IsDead && player.BodyDamage.IsBleeding)
        {
            player.BodyDamage.TickBleed(dt, out var dmg, out var drip);
            var px = player.X + Player.BodyWidth / 2f;
            var py = player.Y + Player.BodyHeight;

            if (drip)
            {
                _events.Add(new CombatEvent
                {
                    Kind = CombatEventKind.BleedDrip,
                    X = px,
                    Y = py,
                    Height = 8f
                });
            }

            if (dmg > 0)
            {
                player.Health.Damage(dmg);
                if (player.Health.IsDead)
                {
                    _events.Add(new CombatEvent
                    {
                        Kind = CombatEventKind.PlayerKilled,
                        X = px,
                        Y = py,
                        Height = _config.BulletHeight,
                        Damage = dmg
                    });
                }
            }
        }
    }

    private void AddWallImpact(float x, float y, float dirX, float dirY, int nx, int ny, int tileId, string weaponId, int ownerPlayerId) =>
        _events.Add(new CombatEvent
        {
            Kind = CombatEventKind.WallImpact,
            X = x + nx * 0.5f,
            Y = y + ny * 0.5f,
            Height = _config.BulletHeight,
            DirX = dirX,
            DirY = dirY,
            NormalX = nx,
            NormalY = ny,
            TileId = tileId,
            WeaponId = weaponId,
            FromPlayer = IsLocalOwner(ownerPlayerId),
            OwnerPlayerId = ownerPlayerId,
            Remote = Net.NetProtocol.IsRemoteSimId(ownerPlayerId)
        });

    private CombatEvent PlayerGunEvent(CombatEventKind kind, float x, float y, string weaponId) => new()
    {
        Kind = kind,
        X = x,
        Y = y,
        Height = _config.BulletHeight,
        WeaponId = weaponId,
        FromPlayer = true,
        OwnerPlayerId = 0
    };

    private static bool IsLocalOwner(int ownerPlayerId) => ownerPlayerId >= 0 && !Net.NetProtocol.IsRemoteSimId(ownerPlayerId);

    private bool FirstWall(TileMap map, float x0, float y0, float x1, float y1, out float t, out int nx, out int ny, out int tileId)
    {
        var hit = false;
        t = float.MaxValue;
        nx = ny = 0;
        tileId = -1;
        if (BulletSweep.SegmentTiles(map, _blocksBullets, x0, y0, x1, y1, out var tt, out var tnx, out var tny, out var tx, out var ty))
        {
            hit = true;
            t = tt;
            nx = tnx;
            ny = tny;
            tileId = map.TileAt(tx, ty);
        }

        foreach (var box in map.SolidBoxes)
        {
            if (BulletSweep.SegmentAabb(x0, y0, x1, y1, box.X, box.Y, box.W, box.H, out var bt, out var bnx, out var bny) &&
                bt < t)
            {
                hit = true;
                t = bt;
                nx = bnx;
                ny = bny;
                tileId = -1;
            }
        }

        return hit;
    }

    private void AddKnock(Npc? npc, float vx, float vy)
    {
        for (var i = 0; i < _knocks.Count; i++)
        {
            if (!ReferenceEquals(_knocks[i].Npc, npc))
                continue;
            _knocks[i] = _knocks[i] with { Vx = _knocks[i].Vx + vx, Vy = _knocks[i].Vy + vy };
            return;
        }

        _knocks.Add(new Knock(npc, vx, vy));
    }

    private void StepKnocks(float dt, TileMap map, Player player)
    {
        var decay = MathF.Exp(-_config.KnockbackDecay * dt);
        for (var i = _knocks.Count - 1; i >= 0; i--)
        {
            var k = _knocks[i];
            var dx = k.Vx * dt;
            var dy = k.Vy * dt;
            if (k.Npc is { } npc)
            {
                var x = npc.X;
                var y = npc.Y;
                Collision.Move(map, ref x, ref y, Npc.BodyWidth, Npc.BodyHeight, dx, dy);
                npc.X = x;
                npc.Y = y;
            }
            else
            {
                player.Push(map, dx, dy);
            }

            k = k with { Vx = k.Vx * decay, Vy = k.Vy * decay };
            if (k.Vx * k.Vx + k.Vy * k.Vy < KnockStopSpeed * KnockStopSpeed)
                _knocks.RemoveAt(i);
            else
                _knocks[i] = k;
        }
    }

    private readonly record struct Knock(Npc? Npc, float Vx, float Vy);
}

/// <summary>Another player's avatar as a bullet target: their simulation id and foot point (LAN).</summary>
public readonly record struct RemoteBody(int SimId, float FootX, float FootY);

/// <summary>A small hittable box on the ground (pixels, ground coordinates): a chicken. <see cref="Id"/> is the scene's.</summary>
public readonly record struct SoftTarget(int Id, float X, float Y, float W, float H);
