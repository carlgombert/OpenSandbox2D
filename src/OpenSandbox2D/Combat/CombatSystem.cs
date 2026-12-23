using OpenSandbox2D.Entities;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Combat;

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
    private readonly List<PendingMelee> _pendingMelees = new();
    private readonly List<PendingExplosion> _pendingExplosions = new();
    private readonly Random _rng;
    private float _playerInvulnerable;
    /// <summary>The shot whose pellets already struck the player: the rest of that blast lands too, i-frames or not.</summary>
    private int _volleyShotId;
    private float _quickMeleeCooldown;
    private int _nextShotId;

    /// <summary>Reload duration multiplier (e.g. 1.35 with Sleight of Hand perk).</summary>
    public float ReloadSpeedScale { get; set; } = 1f;

    /// <summary>
    /// Rounds the local player carries for a gun outside its magazine (null = unlimited). Battle Royale reads the
    /// bag's ammo; <see cref="PlayerReserveDrawn"/> takes what a finished reload loaded.
    /// </summary>
    public Func<Weapon, int>? PlayerReserve { get; set; }
    public Action<Weapon, int>? PlayerReserveDrawn { get; set; }
    /// <summary>Optional Arena match combat rules (null outside Arena matches).</summary>
    public ArenaCombatRules? ArenaRules { get; set; }

    public void SetPlayerInvulnerable(float seconds) => _playerInvulnerable = MathF.Max(_playerInvulnerable, seconds);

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
        var spread = gun.SpreadDegrees * player.BodyDamage.HandlingSpreadScale(gun.Weapon.TwoHanded);
        var reserve = gun.Weapon.IsMelee ? -1 : PlayerReserve?.Invoke(gun.Weapon) ?? -1;
        var tick = gun.Update(dt, trigger, reload, ReloadSpeedScale, reserve);
        if ((tick & GunTick.ReloadFinished) != 0 && gun.LastLoaded > 0 && reserve >= 0)
            PlayerReserveDrawn?.Invoke(gun.Weapon, gun.LastLoaded);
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

    /// <summary>Quick melee cleave (e.g. [V] in Arena) using the combat knife regardless of equipped gun.</summary>
    public bool QuickMelee(Player player, TileMap map, float aimX, float aimY)
    {
        if (_quickMeleeCooldown > 0f || player.Health.IsDead)
            return false;
        if (!_weapons.TryGetValue("combat_knife", out var knife))
            return false;
        var footX = player.X + Player.BodyWidth / 2f;
        var footY = player.Y + Player.BodyHeight;
        if (!TryAimDirection(footX, footY - _config.BulletHeight, aimX, aimY, out var dirX, out var dirY))
        {
            dirX = 0f;
            dirY = 1f;
        }
        _quickMeleeCooldown = MathF.Max(0.35f, knife.FireInterval);
        Fire(footX, footY, dirX, dirY, knife, 0f, player.PlayerId, null, map, hasAim: true, aimX: aimX, aimY: aimY);
        return true;
    }

    /// <summary>An NPC fires its equipped weapon (or default sidearm) at a ground point.</summary>
    public void FireNpc(Npc npc, float targetX, float targetY, TileMap map, string? weaponId = null)
    {
        var chosenId = string.IsNullOrWhiteSpace(weaponId) ? _config.NpcWeapon : weaponId;
        if (npc.IsDead || npc.BodyDamage.IsDisarmed ||
            (!_weapons.TryGetValue(chosenId, out var weapon) && !_weapons.TryGetValue(_config.NpcWeapon, out weapon)))
            return;
        var footX = npc.X + Npc.BodyWidth / 2f;
        var footY = npc.Y + Npc.BodyHeight;
        var dx = targetX - footX;
        var dy = targetY - footY;
        var len = MathF.Sqrt(dx * dx + dy * dy);
        if (len < 0.001f)
            return;
        Fire(footX, footY, dx / len, dy / len, weapon, weapon.SpreadMin * npc.BodyDamage.HandlingSpreadScale(weapon.TwoHanded), -1, npc, map);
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
    public void ApplyNpcHit(Npc npc, int damage, float knockback, float dirX, float dirY, string weaponId, int ownerSimId,
        HitZone zone = HitZone.Torso, byte spriteX = 8, byte spriteY = 13, float traveled = 0f)
    {
        if (npc.IsDead)
            return;
        var canKill = CanKill(npc);
        var w = _weapons.TryGetValue(weaponId, out var weapon) ? weapon : null;
        var hpBefore = npc.Health.Current;
        npc.Health.Damage(damage, minHealth: canKill ? 0 : 1);
        var killed = npc.IsDead;
        if (killed)
            npc.BodyDamage.TimeSinceDeath = 0f;

        // The guest's bullet decided the damage and where it went in; this body (the host's) decides what that
        // tears off, by the same rule as a local hit. The limb shock bonus is not added: the damage is settled.
        var wound = DamageModel.Wound(damage, zone, traveled, w, hpBefore, npc.Health.Max, npc.BodyDamage,
            isPlayerTarget: false, canKill: canKill, postMortem: false, rng: _rng);
        var newlySevered = DismemberedParts.None;
        if (canKill && npc.Health.Max >= 20 && damage > 0)
        {
            npc.BodyDamage.RecordHit(zone, damage, spriteX, spriteY, wound.WoundSeverity, (byte)_rng.Next(256),
                wound.BleedRate, wound.BleedDuration);
            if (wound.NewlySevered != DismemberedParts.None && npc.BodyDamage.Sever(wound.NewlySevered))
                newlySevered = wound.NewlySevered;
            if (!killed && (newlySevered & (DismemberedParts.LeftLeg | DismemberedParts.RightLeg)) != 0 &&
                npc.Health.Current <= npc.Health.Max / 3)
            {
                npc.Health.Damage(npc.Health.Current);   // a lost leg on top of bad wounds is shock, as locally
                npc.BodyDamage.TimeSinceDeath = 0f;
                killed = npc.IsDead;
            }
        }

        var push = knockback * (killed ? _config.DeathKnockbackScale : 1f) * (newlySevered != DismemberedParts.None ? 1.25f : 1f);
        AddKnock(npc, dirX * push, dirY * push);
        var box = Hurtbox.ForNpc(npc, _config.BulletHeight);
        _events.Add(new CombatEvent
        {
            Kind = killed ? CombatEventKind.NpcKilled : CombatEventKind.NpcHit,
            X = box.CenterX,
            Y = box.CenterY,
            Height = Math.Clamp(23f - spriteY, 2f, 22f),
            DirX = dirX,
            DirY = dirY,
            WeaponId = weaponId,
            Npc = npc,
            Damage = damage,
            OwnerPlayerId = ownerSimId,
            Remote = true,
            HitZone = zone,
            Critical = zone == HitZone.Head,
            Severed = newlySevered,
            HeadPopped = newlySevered != DismemberedParts.None && wound.HeadPopped,
            LimbBurst = newlySevered != DismemberedParts.None && wound.LimbBurst,
            SpriteHitX = spriteX,
            SpriteHitY = spriteY,
            WoundSeverity = wound.WoundSeverity,
            Traveled = traveled
        });
    }

    /// <summary>
    /// Guest: the host's snapshot says <paramref name="npc"/> just lost <paramref name="parts"/>. Nothing is dealt;
    /// the limbs fly and the stump bleeds as they would have on the host.
    /// </summary>
    public void ShowNpcDismember(Npc npc, DismemberedParts parts, float dirX, float dirY, string weaponId)
    {
        if (parts == DismemberedParts.None)
            return;
        var box = Hurtbox.ForNpc(npc, _config.BulletHeight);
        _events.Add(new CombatEvent
        {
            Kind = CombatEventKind.NpcHit,
            X = box.CenterX,
            Y = box.CenterY,
            Height = _config.BulletHeight,
            DirX = dirX,
            DirY = dirY,
            WeaponId = weaponId,
            Npc = npc,
            Remote = true,
            Severed = parts,
            WoundSeverity = 3,
            PostMortem = npc.IsDead
        });
    }

    /// <summary>
    /// Arena LAN: a hit on the local player another machine confirmed. Health comes from <paramref name="hit"/>;
    /// the wound, the limbs it takes and the fall are worked out on this body by the same rules as a local hit.
    /// </summary>
    public void ApplyConfirmedPlayerHit(Player player, ConfirmedPlayerHit hit)
    {
        if (player.Health.IsDead || hit.Damage <= 0)
            return;
        var weapon = _weapons.TryGetValue(hit.WeaponId, out var w) ? w : null;
        var hpBefore = hit.HealthAfter >= 0 ? hit.HealthAfter + hit.Damage : player.Health.Current;
        if (hit.HealthAfter < 0)
            player.Health.Damage(hit.Damage);
        else if (hit.HealthAfter == 0)
            player.Health.Damage(player.Health.Current);
        else
            player.Health.Set(hit.HealthAfter);

        var body = player.BodyDamage;
        var zone = hit.Wound == WoundKind.Bullet ? hit.Zone : HitZone.Torso;
        var severed = DismemberedParts.None;
        var headPopped = false;
        var limbBurst = false;
        byte severity = 3;
        if (player.Health.Max >= 20)
        {
            switch (hit.Wound)
            {
                case WoundKind.Blast:
                {
                    var t = Math.Clamp(hit.BlastT, 0f, 1f);
                    severity = (byte)(hit.Damage >= 45 ? 3 : 2);
                    body.RecordHit(HitZone.Torso, hit.Damage, 8, 13, (byte)(hit.Damage >= 55 ? 3 : hit.Damage >= 25 ? 2 : 1),
                        (byte)_rng.Next(256), hit.OwnsHealth ? 6f : 0f, hit.OwnsHealth ? 8f : 0f);
                    if (t >= 0.45f)
                    {
                        body.RecordHit(HitZone.LeftArm, hit.Damage / 3, 4, 12, 2, (byte)_rng.Next(256), 0f, 0f);
                        body.RecordHit(HitZone.RightLeg, hit.Damage / 3, 6, 19, 2, (byte)_rng.Next(256), 0f, 0f);
                    }
                    if (player.Health.IsDead)
                        severed = SeverInBlastKill(body, hit.Direct, t, wasAlreadyDead: false, out headPopped);
                    break;
                }
                case WoundKind.Melee:
                    body.RecordHit(HitZone.Torso, hit.Damage, 8, 12, 3, (byte)_rng.Next(256),
                        hit.OwnsHealth ? weapon?.BleedRate ?? 0f : 0f, hit.OwnsHealth ? 6f : 0f);
                    break;
                default:
                {
                    var wound = DamageModel.Wound(hit.Damage, zone, hit.Traveled, weapon, hpBefore, player.Health.Max, body,
                        isPlayerTarget: true, canKill: true, postMortem: false, rng: _rng);
                    severity = wound.WoundSeverity;
                    body.RecordHit(zone, hit.Damage, hit.SpriteX, hit.SpriteY, wound.WoundSeverity, (byte)_rng.Next(256),
                        hit.OwnsHealth ? wound.BleedRate : 0f, hit.OwnsHealth ? wound.BleedDuration : 0f);
                    if (wound.NewlySevered != DismemberedParts.None && body.Sever(wound.NewlySevered))
                    {
                        severed = wound.NewlySevered;
                        headPopped = wound.HeadPopped;
                        limbBurst = wound.LimbBurst;
                    }
                    if (hit.OwnsHealth && !player.Health.IsDead &&
                        (severed & (DismemberedParts.LeftLeg | DismemberedParts.RightLeg)) != 0 &&
                        player.Health.Current <= player.Health.Max / 3)
                        player.Health.Damage(player.Health.Current);   // losing a leg on top of bad wounds is shock
                    break;
                }
            }
        }

        var height = hit.Wound == WoundKind.Bullet
            ? Math.Clamp(23f - hit.SpriteY, 2f, 22f)
            : _config.BulletHeight;
        _events.Add(new CombatEvent
        {
            Kind = player.Health.IsDead ? CombatEventKind.PlayerKilled : CombatEventKind.PlayerHit,
            X = player.X + Player.BodyWidth * 0.5f,
            Y = player.Y + Player.BodyHeight,
            Height = height,
            DirX = hit.DirX,
            DirY = hit.DirY,
            WeaponId = hit.WeaponId,
            Damage = hit.Damage,
            OwnerPlayerId = -1,
            // Remote: the match already scored this hit where it was confirmed; it is here for the body and the show.
            Remote = true,
            HitZone = zone,
            Critical = hit.Wound == WoundKind.Blast ? hit.Direct : zone == HitZone.Head,
            Radius = hit.Wound == WoundKind.Blast ? MathF.Max(0.15f, hit.BlastT) : 0f,
            Player = player,
            Severed = severed,
            HeadPopped = severed != DismemberedParts.None && headPopped,
            LimbBurst = severed != DismemberedParts.None && limbBurst,
            SpriteHitX = hit.Wound == WoundKind.Bullet ? hit.SpriteX : (byte)8,
            SpriteHitY = hit.Wound == WoundKind.Bullet ? hit.SpriteY : (byte)13,
            WoundSeverity = severity,
            Wound = hit.Wound,
            Traveled = hit.Traveled
        });
    }

    /// <summary>
    /// Blunt impact from a thrown object on an NPC: deals damage, shoves with knockback, and optionally
    /// floors them (<see cref="Npc.KnockdownTimer"/>). Pure, host-authoritative.
    /// </summary>
    public bool ApplyBluntNpcHit(
        Npc npc,
        int damage,
        float knockback,
        float knockdownSeconds,
        float dirX,
        float dirY,
        int ownerPlayerId,
        string? ownerNpcId = null)
    {
        if (npc.IsDead || npc.OffStage || npc.BeingCarried)
            return false;
        if (npc.IsMissionAlly && ownerPlayerId >= 0)
            return false;

        var canKill = CanKill(npc);
        if (AppliesNpcDamage && damage > 0)
        {
            npc.Health.Damage(damage, minHealth: canKill ? 0 : 1);
            if (npc.IsDead)
                npc.BodyDamage.TimeSinceDeath = 0f;
        }

        var killed = AppliesNpcDamage && npc.IsDead;
        if (!killed && knockdownSeconds > 0f)
        {
            npc.KnockdownTimer = MathF.Max(npc.KnockdownTimer, knockdownSeconds);
            npc.ResetVelocity();
        }

        var push = knockback * (killed ? _config.DeathKnockbackScale : 1f);
        if (push > 0.1f)
            AddKnock(npc, dirX * push, dirY * push);

        var cx = npc.X + Npc.BodyWidth * 0.5f;
        var cy = npc.Y + Npc.BodyHeight;
        _events.Add(new CombatEvent
        {
            Kind = killed ? CombatEventKind.NpcKilled : CombatEventKind.NpcHit,
            X = cx,
            Y = cy,
            Height = _config.BulletHeight,
            DirX = dirX,
            DirY = dirY,
            WeaponId = "thrown",
            Npc = npc,
            FromPlayer = IsLocalOwner(ownerPlayerId),
            // A LAN guest's throw applied on the host: the guest is the attacker, not the host's player.
            Remote = Net.NetProtocol.IsRemoteSimId(ownerPlayerId),
            Damage = damage,
            OwnerPlayerId = ownerPlayerId,
            OwnerNpcId = ownerNpcId,
            HitZone = HitZone.Torso
        });
        return true;
    }

    /// <summary>Blunt impact from an NPC-thrown object on the local player.</summary>
    public bool ApplyBluntPlayerHit(
        Player player,
        int damage,
        float knockback,
        float dirX,
        float dirY,
        string? ownerNpcId = null)
    {
        if (player.Health.IsDead || _playerInvulnerable > 0f)
            return false;
        var deferred = ArenaRules?.DefersLocalDamage(isRemote: false) == true;
        if (!deferred && damage > 0)
            player.Health.Damage(damage);
        if (!deferred)
            _playerInvulnerable = MathF.Max(_playerInvulnerable, 0.25f);
        if (knockback > 0.1f)
            AddKnock(null, dirX * knockback, dirY * knockback);

        var px = player.X + Player.BodyWidth * 0.5f;
        var py = player.Y + Player.BodyHeight;
        _events.Add(new CombatEvent
        {
            Kind = player.Health.IsDead ? CombatEventKind.PlayerKilled : CombatEventKind.PlayerHit,
            X = px,
            Y = py,
            Height = _config.BulletHeight,
            DirX = dirX,
            DirY = dirY,
            WeaponId = "thrown",
            Player = player,
            FromPlayer = false,
            Damage = damage,
            OwnerPlayerId = -1,
            OwnerNpcId = ownerNpcId,
            Deferred = deferred
        });
        return true;
    }

    /// <summary>
    /// LAN: a blast another machine already resolved (a guest's view of a Mortar Strike shell). Flash, sound and
    /// scorch only: nobody here takes damage from it.
    /// </summary>
    public void ShowExplosion(float x, float y, float radius, string weaponId) =>
        _events.Add(new CombatEvent
        {
            Kind = CombatEventKind.Explosion,
            X = x,
            Y = y,
            Height = _config.BulletHeight * 0.65f,
            Radius = radius,
            WeaponId = weaponId,
            Remote = true
        });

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
        _quickMeleeCooldown = MathF.Max(0f, _quickMeleeCooldown - dt);
        ResolvePendingMelees(map, npcs, player);
        ResolvePendingExplosions(map, npcs, player);
        StepKnocks(dt, map, player);
        StepBleeding(dt, npcs, player);
        StepProjectiles(dt, map, npcs, player);
    }

    private int ResolveShooterTeam(int ownerPlayerId, Npc? shooter)
    {
        if (ArenaRules is null)
            return -1;
        if (shooter is not null)
            return shooter.ArenaTeam;
        if (ownerPlayerId >= 0)
        {
            if (Net.NetProtocol.IsRemoteSimId(ownerPlayerId))
                return ArenaRules.RemotePlayerTeam?.Invoke(ownerPlayerId) ?? 0;
            return ArenaRules.LocalTeam;
        }
        return 0;
    }

    private bool ArenaCanHitTeam(int attackerTeam, int targetTeam)
    {
        if (ArenaRules is null)
            return true;
        if (ArenaRules.FriendlyFire)
            return true;
        if (attackerTeam <= 0 || targetTeam <= 0)
            return true;
        return attackerTeam != targetTeam;
    }

    /// <summary>Respawn: clear the air, refill every magazine.</summary>
    public void Reset()
    {
        _projectiles.Clear();
        _knocks.Clear();
        _pendingMelees.Clear();
        _pendingExplosions.Clear();
        _playerInvulnerable = 0f;
        _volleyShotId = 0;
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
        var fromPlayer = IsLocalOwner(ownerPlayerId);
        var isRemote = Net.NetProtocol.IsRemoteSimId(ownerPlayerId);
        var shotId = ++_nextShotId;
        var tierScale = ArenaRules?.ShotDamageScale?.Invoke(ownerPlayerId, shooter?.Id, weapon.Id) ?? 1f;
        var shotDamage = ScaleDamage(weapon.Damage, tierScale);
        var blastDamage = ScaleDamage(weapon.BlastDamage, tierScale);

        if (weapon.IsMelee)
        {
            _events.Add(new CombatEvent
            {
                Kind = CombatEventKind.MeleeSlash,
                X = footX,
                Y = footY,
                Height = _config.BulletHeight,
                DirX = dirX,
                DirY = dirY,
                Radius = weapon.Range,
                WeaponId = weapon.Id,
                FromPlayer = fromPlayer,
                Npc = shooter,
                OwnerPlayerId = ownerPlayerId,
                Remote = isRemote
            });
            if (!harmless)
            {
                _pendingMelees.Add(new PendingMelee(
                    footX, footY, dirX, dirY, weapon, ownerPlayerId, shooter,
                    shooter is { IsMissionAlly: true }, isRemote, ResolveShooterTeam(ownerPlayerId, shooter)));
            }

            return;
        }

        var reach = weapon.HoldDistance + weapon.MuzzleLength;
        var muzzleX = footX + dirX * reach;
        var muzzleY = footY + dirY * reach;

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
            Remote = isRemote
        });

        // Gun barrel poking through a wall: the shot hits the wall right there (explosive rounds detonate!).
        if (FirstWall(map, footX, footY, muzzleX, muzzleY, out var wt, out var wnx, out var wny, out var tileId))
        {
            var wx = footX + (muzzleX - footX) * wt;
            var wy = footY + (muzzleY - footY) * wt;
            AddWallImpact(wx, wy, dirX, dirY, wnx, wny, tileId, weapon.Id, ownerPlayerId);
            if (weapon.IsExplosive && !harmless)
            {
                _pendingExplosions.Add(new PendingExplosion(
                    wx + wnx * 2f, wy + wny * 2f, weapon.BlastRadius, blastDamage, weapon.SelfDamageScale,
                    weapon.Id, ownerPlayerId, shooter?.Id, ResolveShooterTeam(ownerPlayerId, shooter), isRemote, shooter is { IsMissionAlly: true }));
            }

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
                shotDamage,
                ownerPlayerId)
            {
                OwnerNpcId = shooter?.Id,
                TeamId = ResolveShooterTeam(ownerPlayerId, shooter),
                WeaponId = weapon.Id,
                Kind = weapon.ProjectileKind,
                BlastRadius = weapon.BlastRadius,
                BlastDamage = blastDamage,
                SelfDamageScale = weapon.SelfDamageScale,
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

    private static int ScaleDamage(int damage, float scale) =>
        damage <= 0 || MathF.Abs(scale - 1f) < 0.001f ? damage : Math.Max(1, (int)MathF.Round(damage * scale));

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

        if ((p.FromPlayer || p.FromAlly || ArenaRules is not null) && !p.Harmless)
        {
            foreach (var npc in npcs)
            {
                // Allow remaining pellets of a killing blast (or rapid fire within 0.22s of collapse) to tear into the falling body.
                var fallingCorpse = npc.IsDead && p.Pellet && npc.BodyDamage.TimeSinceDeath <= 0.22f && CanKill(npc);
                if (npc.IsDead && !fallingCorpse)
                    continue;
                if (ArenaRules is not null)
                {
                    if (string.Equals(npc.Id, p.OwnerNpcId, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (!ArenaCanHitTeam(p.TeamId, npc.ArenaTeam))
                        continue;
                    if (ArenaRules.IsBotInvulnerable?.Invoke(npc.Id) == true)
                        continue;
                }
                else
                {
                    if (npc.IsMissionAlly || (p.FromAlly && !npc.IsMissionEnemy))
                        continue;
                }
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
        var canHitLocalPlayer = p.OwnerPlayerId != player.PlayerId && !p.FromAlly && !p.Harmless
            && (ArenaRules is null || ArenaCanHitTeam(p.TeamId, ArenaRules.LocalTeam));
        if (canHitLocalPlayer)
        {
            var sameVolley = p.Pellet && p.ShotId != 0 && p.ShotId == _volleyShotId;
            if ((_playerInvulnerable <= 0f || sameVolley) && !player.Health.IsDead)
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
            if (ArenaRules is null)
            {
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
            if (ArenaRules is not null)
            {
                var targetTeam = ArenaRules.RemotePlayerTeam?.Invoke(body.SimId) ?? 0;
                if (!ArenaCanHitTeam(p.TeamId, targetTeam))
                    continue;
            }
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
            if (p.IsExplosive && !p.Harmless)
            {
                // Offset wall detonations slightly off the surface so cover-shield raycasts don't start inside the wall.
                var ex = hitKind == 1 ? hx + nx * 2f : hx;
                var ey = hitKind == 1 ? hy + ny * 2f : hy;
                if (hitKind == 1)
                    AddWallImpact(hx, hy, dirX, dirY, nx, ny, tileId, p.WeaponId, p.OwnerPlayerId);
                ResolveExplosion(ex, ey, p.BlastRadius, p.BlastDamage, p.SelfDamageScale, p.WeaponId,
                    p.OwnerPlayerId, p.IsRemote, p.FromAlly, map, npcs, player,
                    directNpc: hitKind == 2 ? hitNpc : null, directPlayer: hitKind == 3,
                    ownerNpcId: p.OwnerNpcId, attackerTeam: p.TeamId);
                return;
            }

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
                    HitRemoteBody(hitBody, p, hx, hy, dirX, dirY);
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
            if (p.IsExplosive && !p.Harmless)
            {
                ResolveExplosion(p.X, p.Y, p.BlastRadius, p.BlastDamage, p.SelfDamageScale, p.WeaponId,
                    p.OwnerPlayerId, p.IsRemote, p.FromAlly, map, npcs, player,
                    ownerNpcId: p.OwnerNpcId, attackerTeam: p.TeamId);
                return;
            }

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

        var appliedDamage = result.Damage;
        if (ArenaRules is not null)
        {
            if (ArenaRules.HeadshotsOnly && loc.Zone != HitZone.Head && p.Kind == ProjectileKind.Bullet)
                appliedDamage = 0;
            else if (appliedDamage > 0)
            {
                appliedDamage = Math.Max(1, (int)MathF.Round(appliedDamage * ArenaRules.DamageScale));
                if (loc.Zone != HitZone.Head && npc.ArenaArmorHp > 0 && deals && !postMortem)
                {
                    int absorbed = Math.Min(npc.ArenaArmorHp, appliedDamage);
                    npc.ArenaArmorHp -= absorbed;
                    appliedDamage -= absorbed;
                }
            }
        }

        var newlySevered = DismemberedParts.None;
        // A guest deals nothing, but the hole shows where its bullet (or a replayed one) went in. The host's
        // snapshot brings the limbs it severs.
        if (!AppliesNpcDamage && canKill && !postMortem && appliedDamage > 0 && npc.Health.Max >= 20)
            npc.BodyDamage.RecordHit(result.Zone, appliedDamage, loc.SpriteX, loc.SpriteY, result.WoundSeverity,
                (byte)_rng.Next(256), 0f, 0f);
        if (deals)
        {
            if (!postMortem && appliedDamage > 0)
            {
                npc.Health.Damage(appliedDamage, minHealth: canKill ? 0 : 1);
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
            Damage = p.IsRemote || postMortem ? 0 : appliedDamage,
            OwnerPlayerId = p.OwnerPlayerId,
            OwnerNpcId = p.OwnerNpcId,
            Remote = p.IsRemote,
            HitZone = result.Zone,
            Severed = newlySevered,
            HeadPopped = result.HeadPopped,
            LimbBurst = newlySevered != DismemberedParts.None && result.LimbBurst,
            Critical = result.Critical,
            SpriteHitX = loc.SpriteX,
            SpriteHitY = loc.SpriteY,
            WoundSeverity = result.WoundSeverity,
            Traveled = p.Traveled,
            PostMortem = postMortem
        });
    }

    /// <summary>
    /// A bullet struck another player's avatar (LAN). Nothing is dealt here: the event carries the damage the
    /// owner of the match applies, worked out by the same zone, falloff and Arena rules as a hit on the local player.
    /// </summary>
    private void HitRemoteBody(RemoteBody body, Projectile p, float x, float y, float dirX, float dirY)
    {
        var weapon = _weapons.TryGetValue(p.WeaponId, out var w) ? w : null;
        var box = Hurtbox.ForPlayerFoot(body.FootX, body.FootY, p.Height);
        var loc = HitLocation.Resolve(
            p.PrevX, p.PrevY, dirX, dirY, p.Height,
            p.HasAimPoint, p.AimX, p.AimY,
            body.FootX, body.FootY, box, body.Facing, DismemberedParts.None);
        var damage = DamageModel.ComputeDamage(p.Damage, loc.Zone, p.Traveled, weapon, targetArmor: 0f, isPlayerTarget: true);
        if (ArenaRules is not null)
        {
            if (ArenaRules.HeadshotsOnly && loc.Zone != HitZone.Head && p.Kind == ProjectileKind.Bullet)
                damage = 0;
            else if (damage > 0)
                damage = Math.Max(1, (int)MathF.Round(damage * ArenaRules.DamageScale));
        }

        var severity = (byte)(damage >= 42 ? 3 : damage >= 20 ? 2 : 1);
        if (damage > 0)
            body.Damage?.RecordHit(loc.Zone, damage, loc.SpriteX, loc.SpriteY, severity, (byte)_rng.Next(256), 0f, 0f);

        _events.Add(new CombatEvent
        {
            Kind = CombatEventKind.RemotePlayerHit,
            X = x,
            Y = y,
            Height = p.Height,
            DirX = dirX,
            DirY = dirY,
            WeaponId = p.WeaponId,
            FromPlayer = p.FromLocalPlayer,
            Damage = damage,
            OwnerPlayerId = p.OwnerPlayerId,
            OwnerNpcId = p.OwnerNpcId,
            Remote = p.IsRemote,
            HitZone = loc.Zone,
            Critical = loc.Zone == HitZone.Head,
            SpriteHitX = loc.SpriteX,
            SpriteHitY = loc.SpriteY,
            WoundSeverity = severity,
            Traveled = p.Traveled,
            TileId = body.SimId
        });
    }

    /// <summary>
    /// A blast that kills (or hits an already dead body) tears it apart by how close it was: obliterated at the core,
    /// two or three limbs mid-range, one at the edge. Same for NPCs and the player.
    /// </summary>
    private DismemberedParts SeverInBlastKill(BodyDamageState body, bool isDirect, float t, bool wasAlreadyDead, out bool headPopped)
    {
        headPopped = false;
        if (isDirect || t >= 0.56f)
        {
            var allParts = DismemberedParts.Obliterated
                | DismemberedParts.Head
                | DismemberedParts.LeftArm
                | DismemberedParts.RightArm
                | DismemberedParts.LeftLeg
                | DismemberedParts.RightLeg
                | DismemberedParts.TorsoShredded;
            var severed = body.SeverMask(allParts);
            headPopped = (severed & DismemberedParts.Head) != 0 && isDirect && _rng.NextDouble() < 0.40;
            return severed;
        }

        if (t >= 0.28f)
        {
            var toSever = DismemberedParts.TorsoShredded;
            DismemberedParts[] limbPool =
            {
                DismemberedParts.LeftLeg,
                DismemberedParts.RightLeg,
                DismemberedParts.LeftArm,
                DismemberedParts.RightArm,
                DismemberedParts.Head
            };
            var count = t >= 0.44f ? 3 : 2;
            var start = _rng.Next(limbPool.Length);
            for (var k = 0; k < count; k++)
                toSever |= limbPool[(start + k) % limbPool.Length];
            return body.SeverMask(toSever);
        }

        if (wasAlreadyDead)
            return DismemberedParts.None;
        var part = _rng.Next(2) == 0 ? DismemberedParts.LeftLeg : DismemberedParts.RightArm;
        return body.SeverMask(part);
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
            player.BodyDamage, isPlayerTarget: true, canKill: true,
            postMortem: false, rng: _rng);

        var appliedDamage = result.Damage;
        var deferred = ArenaRules?.DefersLocalDamage(p.IsRemote) == true;
        if (ArenaRules is not null)
        {
            if (ArenaRules.HeadshotsOnly && loc.Zone != HitZone.Head && p.Kind == ProjectileKind.Bullet)
                appliedDamage = 0;
            else if (appliedDamage > 0)
            {
                appliedDamage = Math.Max(1, (int)MathF.Round(appliedDamage * ArenaRules.DamageScale));
                // A deferred hit's armor is spent by whoever applies it.
                if (!deferred && loc.Zone != HitZone.Head && ArenaRules.LocalPlayerArmorAbsorb is not null)
                    appliedDamage = ArenaRules.LocalPlayerArmorAbsorb(appliedDamage);
            }
        }

        if (appliedDamage > 0 && !deferred)
            player.Health.Damage(appliedDamage);
        var playerSevered = DismemberedParts.None;
        if (player.Health.Max >= 20 && appliedDamage > 0 && !deferred)
        {
            player.BodyDamage.RecordHit(
                result.Zone, appliedDamage, loc.SpriteX, loc.SpriteY, result.WoundSeverity,
                (byte)_rng.Next(256), result.BleedRate, result.BleedDuration);
            // limbs come off the player exactly as they do off anyone else
            if (result.NewlySevered != DismemberedParts.None && player.BodyDamage.Sever(result.NewlySevered))
                playerSevered = result.NewlySevered;
            if (!player.Health.IsDead &&
                (playerSevered & (DismemberedParts.LeftLeg | DismemberedParts.RightLeg)) != 0 &&
                player.Health.Current <= player.Health.Max / 3)
                player.Health.Damage(player.Health.Current);   // losing a leg on top of bad wounds is shock
        }

        // A deferred hit grants no i-frames: they would shield the player from hits this machine does deal.
        if (!deferred)
        {
            _playerInvulnerable = ArenaRules is not null ? 0.08f : _config.PlayerInvulnerable;
            // a point-blank shotgun hits the player with every pellet, the way it hits anyone else
            _volleyShotId = p.Pellet ? p.ShotId : 0;
        }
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
            Damage = appliedDamage,
            OwnerPlayerId = p.OwnerPlayerId,
            OwnerNpcId = p.OwnerNpcId,
            Remote = p.IsRemote,
            HitZone = result.Zone,
            Critical = loc.Zone == HitZone.Head,
            Deferred = deferred,
            Player = player,
            Severed = playerSevered,
            HeadPopped = playerSevered != DismemberedParts.None && result.HeadPopped,
            LimbBurst = playerSevered != DismemberedParts.None && result.LimbBurst,
            SpriteHitX = loc.SpriteX,
            SpriteHitY = loc.SpriteY,
            WoundSeverity = result.WoundSeverity,
            Traveled = p.Traveled
        });
    }

    /// <summary>
    /// Harness: <paramref name="weaponId"/> fires point-blank into the player from the west, its path
    /// <paramref name="groundOffset"/> px from the feet (-9 the head, 0 the body, +6 the legs). Every pellet lands.
    /// </summary>
    public bool DebugShootPlayer(Player player, string weaponId, float groundOffset)
    {
        if (!_weapons.TryGetValue(weaponId, out var w))
            return false;
        var footX = player.X + Player.BodyWidth / 2f;
        var y = player.Y + Player.BodyHeight + groundOffset;
        var shotId = ++_nextShotId;
        for (var i = 0; i < Math.Max(1, w.PelletCount) && !player.Health.IsDead; i++)
        {
            var p = new Projectile(footX - 14f, y, 1f, 0f, w.Damage, -1)
            {
                WeaponId = w.Id,
                Height = _config.BulletHeight,
                Pellet = w.PelletCount > 1,
                ShotId = shotId,
                OwnerNpcId = "__harness"
            };
            HitPlayer(player, p, footX - 4f, y, 1f, 0f);
        }

        return true;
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

            // Arena: wounds drip but don't tick damage (a bleed-out kill has no shooter to credit).
            if (dmg > 0 && AppliesNpcDamage && ArenaRules is null)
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

            if (dmg > 0 && ArenaRules is null)
            {
                player.Health.Damage(dmg);
                if (player.Health.IsDead)
                {
                    _events.Add(new CombatEvent
                    {
                        Kind = CombatEventKind.PlayerKilled,
                        Player = player,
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

    /// <summary>
    /// Shots travel along the shooter's foot line. A body pressed against a wall or prop south of it has its feet
    /// exactly on that wall's top edge, and edge-inclusive tests would call every shot from there a hit at the
    /// muzzle. Lifting the swept line a fraction of a pixel north keeps that edge out of the way; it changes
    /// nothing else, since no body can stand with its feet on a wall's bottom edge.
    /// </summary>
    private const float FootLineLift = 0.25f;

    private bool FirstWall(TileMap map, float x0, float y0, float x1, float y1, out float t, out int nx, out int ny, out int tileId)
    {
        y0 -= FootLineLift;
        y1 -= FootLineLift;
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

    /// <summary>
    /// Shared wall-shielded radial explosion solver used by RPG-7 rockets and Mortar Strikes.
    /// Damages living NPCs, the local player (scaled by <paramref name="selfDamageScale"/> if self-inflicted),
    /// remote players, and soft targets within <paramref name="radius"/> px.
    /// </summary>
    public void ResolveExplosion(
        float ex,
        float ey,
        float radius,
        int blastDamage,
        float selfDamageScale,
        string weaponId,
        int ownerPlayerId,
        bool isRemote,
        bool fromAlly,
        TileMap map,
        IReadOnlyList<Npc> npcs,
        Player player,
        Npc? directNpc = null,
        bool directPlayer = false,
        string? ownerNpcId = null,
        int attackerTeam = -1)
    {
        if (radius <= 0f || blastDamage <= 0)
            return;

        var fromLocal = IsLocalOwner(ownerPlayerId);
        var fromPlayer = ownerPlayerId >= 0;
        var weapon = _weapons.TryGetValue(weaponId, out var w) ? w : null;
        var knockBase = weapon?.Knockback ?? 160f;
        var dmgScale = ArenaRules?.DamageScale ?? 1f;

        _events.Add(new CombatEvent
        {
            Kind = CombatEventKind.Explosion,
            X = ex,
            Y = ey,
            Height = _config.BulletHeight * 0.65f,
            Radius = radius,
            Damage = blastDamage,
            WeaponId = weaponId,
            FromPlayer = fromLocal,
            OwnerPlayerId = ownerPlayerId,
            OwnerNpcId = ownerNpcId,
            Remote = isRemote
        });

        var dealsNpc = AppliesNpcDamage && !isRemote;

        if (fromPlayer || fromAlly || ArenaRules is not null)
        {
            foreach (var npc in npcs)
            {
                var wasAlreadyDead = npc.IsDead;
                var canKill = CanKill(npc);
                // Already-dead corpses caught in a subsequent blast can still be blown apart into gibs!
                if (wasAlreadyDead && (!canKill || npc.BodyDamage.IsObliterated))
                    continue;
                var selfNpc = ownerNpcId is not null && string.Equals(npc.Id, ownerNpcId, StringComparison.OrdinalIgnoreCase);
                if (!wasAlreadyDead)
                {
                    if (ArenaRules is not null)
                    {
                        if (!selfNpc && !ArenaCanHitTeam(attackerTeam, npc.ArenaTeam))
                            continue;
                        if (ArenaRules.IsBotInvulnerable?.Invoke(npc.Id) == true)
                            continue;
                    }
                    else if (npc.IsMissionAlly || (fromAlly && !npc.IsMissionEnemy))
                    {
                        continue;
                    }
                }
                var cx = npc.X + Npc.BodyWidth * 0.5f;
                var cy = npc.Y + Npc.BodyHeight;
                var dx = cx - ex;
                var dy = cy - ey;
                var dist = MathF.Sqrt(dx * dx + dy * dy);
                var isDirect = ReferenceEquals(npc, directNpc);
                if (!isDirect && dist > radius + 6f)
                    continue;
                if (!isDirect && FirstWall(map, ex, ey, cx, cy, out _, out _, out _, out _))
                    continue;

                var t = isDirect ? 1f : Math.Clamp(1f - dist / radius, 0f, 1f);
                // Outer blasts only re-gib existing corpses if reasonably close
                if (wasAlreadyDead && t < 0.35f)
                    continue;

                var scale = selfNpc ? selfDamageScale : 1f;
                if (scale <= 0f) continue;
                var dmg = wasAlreadyDead ? 0 : Math.Max(1, (int)MathF.Round(blastDamage * (0.3f + 0.7f * t) * scale * dmgScale));
                if (!wasAlreadyDead && ArenaRules is not null && npc.ArenaArmorHp > 0 && dealsNpc)
                {
                    int absorbed = Math.Min(npc.ArenaArmorHp, dmg);
                    npc.ArenaArmorHp -= absorbed;
                    dmg -= absorbed;
                }
                var (nx, ny) = dist > 0.01f ? (dx / dist, dy / dist) : (0f, 1f);
                var newlySevered = DismemberedParts.None;
                var headPopped = false;

                if (dealsNpc)
                {
                    if (!wasAlreadyDead && dmg > 0)
                    {
                        npc.Health.Damage(dmg, minHealth: canKill ? 0 : 1);
                        if (npc.IsDead)
                            npc.BodyDamage.TimeSinceDeath = 0f;
                    }

                    if (canKill && npc.Health.Max >= 20)
                    {
                        if (!wasAlreadyDead)
                        {
                            var sev = (byte)(dmg >= 55 ? 3 : dmg >= 25 ? 2 : 1);
                            npc.BodyDamage.RecordHit(HitZone.Torso, dmg, 8, 13, sev, (byte)_rng.Next(256),
                                bleedRate: 6f, bleedDuration: 8f);
                            // Shrapnel peppers limbs/head on heavy blasts
                            if (t >= 0.45f)
                            {
                                npc.BodyDamage.RecordHit(HitZone.LeftArm, dmg / 3, 4, 12, 2, (byte)_rng.Next(256), 2f, 5f);
                                npc.BodyDamage.RecordHit(HitZone.RightLeg, dmg / 3, 6, 19, 2, (byte)_rng.Next(256), 2f, 5f);
                            }
                        }

                        if (npc.IsDead)
                            newlySevered = SeverInBlastKill(npc.BodyDamage, isDirect, t, wasAlreadyDead, out headPopped);
                    }

                    var blastKnockMult = npc.IsDead
                        ? (npc.BodyDamage.IsObliterated ? 0.25f : _config.DeathKnockbackScale * 2.1f)
                        : 1.45f;
                    var push = knockBase * (0.45f + 0.85f * t) * blastKnockMult;
                    AddKnock(npc, nx * push, ny * push);
                }

                var killed = dealsNpc && !wasAlreadyDead && npc.IsDead;
                _events.Add(new CombatEvent
                {
                    Kind = killed ? CombatEventKind.NpcKilled : CombatEventKind.NpcHit,
                    X = cx,
                    Y = cy,
                    Height = _config.BulletHeight,
                    DirX = nx,
                    DirY = ny,
                    Radius = MathF.Max(0.15f, t), // Blast intensity 0..1 for explosive gore/ragdoll scaling
                    WeaponId = weaponId,
                    Npc = npc,
                    FromPlayer = fromLocal,
                    Damage = isRemote || wasAlreadyDead ? 0 : dmg,
                    OwnerPlayerId = ownerPlayerId,
                    OwnerNpcId = ownerNpcId,
                    Remote = isRemote,
                    HitZone = HitZone.Torso,
                    Severed = newlySevered,
                    HeadPopped = headPopped,
                    Critical = isDirect,
                    PostMortem = wasAlreadyDead,
                    SpriteHitX = 8,
                    SpriteHitY = 13,
                    WoundSeverity = 3
                });
            }
        }

        // Player blast damage (including self-damage from close-range RPGs!).
        var blastCanHitPlayer = !fromAlly && !player.Health.IsDead && _playerInvulnerable <= 0f
            && (ArenaRules is null || ownerPlayerId == player.PlayerId || ArenaCanHitTeam(attackerTeam, ArenaRules.LocalTeam));
        if (blastCanHitPlayer)
        {
            var selfHit = ownerPlayerId == player.PlayerId;
            var scale = selfHit ? selfDamageScale : 1f;
            if (scale > 0f)
            {
                var px = player.X + Player.BodyWidth * 0.5f;
                var py = player.Y + Player.BodyHeight;
                var dx = px - ex;
                var dy = py - ey;
                var dist = MathF.Sqrt(dx * dx + dy * dy);
                if (directPlayer || (dist <= radius + 6f && !FirstWall(map, ex, ey, px, py, out _, out _, out _, out _)))
                {
                    var t = directPlayer ? 1f : Math.Clamp(1f - dist / radius, 0f, 1f);
                    var dmg = Math.Max(1, (int)MathF.Round(blastDamage * (0.3f + 0.7f * t) * scale * dmgScale));
                    var deferred = ArenaRules?.DefersLocalDamage(isRemote) == true;
                    if (!deferred && ArenaRules?.LocalPlayerArmorAbsorb is not null)
                        dmg = ArenaRules.LocalPlayerArmorAbsorb(dmg);
                    var (nx, ny) = dist > 0.01f ? (dx / dist, dy / dist) : (0f, 1f);
                    if (dmg > 0 && !deferred)
                        player.Health.Damage(dmg);
                    if (player.Health.Max >= 20 && dmg > 0 && !deferred)
                    {
                        // same wounds an NPC takes from this blast: a bleeding torso, shrapnel in the limbs up close
                        var sev = (byte)(dmg >= 55 ? 3 : dmg >= 25 ? 2 : 1);
                        player.BodyDamage.RecordHit(HitZone.Torso, dmg, 8, 13, sev, (byte)_rng.Next(256),
                            bleedRate: 6f, bleedDuration: 8f);
                        if (t >= 0.45f)
                        {
                            player.BodyDamage.RecordHit(HitZone.LeftArm, dmg / 3, 4, 12, 2, (byte)_rng.Next(256), 2f, 5f);
                            player.BodyDamage.RecordHit(HitZone.RightLeg, dmg / 3, 6, 19, 2, (byte)_rng.Next(256), 2f, 5f);
                        }
                    }
                    var blastSevered = DismemberedParts.None;
                    var blastHeadPopped = false;
                    if (player.Health.IsDead && player.Health.Max >= 20)
                        blastSevered = SeverInBlastKill(player.BodyDamage, directPlayer, t, wasAlreadyDead: false, out blastHeadPopped);
                    if (!deferred)
                        _playerInvulnerable = ArenaRules is not null ? 0.1f : _config.PlayerInvulnerable;
                    AddKnock(null, nx * _config.PlayerHitKnockback * (0.5f + 0.8f * t), ny * _config.PlayerHitKnockback * (0.5f + 0.8f * t));
                    _events.Add(new CombatEvent
                    {
                        Kind = player.Health.IsDead ? CombatEventKind.PlayerKilled : CombatEventKind.PlayerHit,
                        X = px,
                        Y = py,
                        Height = _config.BulletHeight,
                        DirX = nx,
                        DirY = ny,
                        WeaponId = weaponId,
                        FromPlayer = false,
                        Damage = dmg,
                        OwnerPlayerId = ownerPlayerId,
                        OwnerNpcId = ownerNpcId,
                        Remote = isRemote,
                        HitZone = HitZone.Torso,
                        Critical = directPlayer,
                        Deferred = deferred,
                        Radius = MathF.Max(0.15f, t),
                        Player = player,
                        Severed = blastSevered,
                        HeadPopped = blastHeadPopped,
                        SpriteHitX = 8,
                        SpriteHitY = 13,
                        WoundSeverity = (byte)(dmg >= 45 ? 3 : 2),
                        Wound = WoundKind.Blast
                    });
                }
            }
        }

        if (!fromAlly)
        {
            foreach (var body in RemoteBodies)
            {
                if (ArenaRules is not null && body.SimId != ownerPlayerId)
                {
                    var targetTeam = ArenaRules.RemotePlayerTeam?.Invoke(body.SimId) ?? 0;
                    if (!ArenaCanHitTeam(attackerTeam, targetTeam))
                        continue;
                }
                var dx = body.FootX - ex;
                var dy = body.FootY - ey;
                var dist = MathF.Sqrt(dx * dx + dy * dy);
                if (dist > radius + 6f || FirstWall(map, ex, ey, body.FootX, body.FootY, out _, out _, out _, out _))
                    continue;
                var t = Math.Clamp(1f - dist / radius, 0f, 1f);
                var scale = body.SimId == ownerPlayerId ? selfDamageScale : 1f;
                if (scale <= 0f)
                    continue;
                var dmg = Math.Max(1, (int)MathF.Round(blastDamage * (0.3f + 0.7f * t) * scale * dmgScale));
                var (nx, ny) = dist > 0.01f ? (dx / dist, dy / dist) : (0f, 1f);
                body.Damage?.RecordHit(HitZone.Torso, dmg, 8, 13, (byte)(dmg >= 55 ? 3 : dmg >= 25 ? 2 : 1),
                    (byte)_rng.Next(256), 0f, 0f);
                _events.Add(new CombatEvent
                {
                    Kind = CombatEventKind.RemotePlayerHit,
                    X = body.FootX,
                    Y = body.FootY,
                    Height = _config.BulletHeight,
                    DirX = nx,
                    DirY = ny,
                    WeaponId = weaponId,
                    FromPlayer = fromLocal,
                    Damage = dmg,
                    OwnerPlayerId = ownerPlayerId,
                    OwnerNpcId = ownerNpcId,
                    Remote = isRemote,
                    HitZone = HitZone.Torso,
                    Radius = MathF.Max(0.15f, t),
                    SpriteHitX = 8,
                    SpriteHitY = 13,
                    Wound = WoundKind.Blast,
                    TileId = body.SimId
                });
            }
        }

        if (fromPlayer)
        {
            foreach (var soft in SoftTargets)
            {
                var sx = soft.X + soft.W * 0.5f;
                var sy = soft.Y + soft.H * 0.5f;
                var dx = sx - ex;
                var dy = sy - ey;
                var dist = MathF.Sqrt(dx * dx + dy * dy);
                if (dist > radius + 6f || FirstWall(map, ex, ey, sx, sy, out _, out _, out _, out _))
                    continue;
                var (nx, ny) = dist > 0.01f ? (dx / dist, dy / dist) : (0f, 1f);
                _events.Add(new CombatEvent
                {
                    Kind = CombatEventKind.SoftTargetHit,
                    X = sx,
                    Y = sy,
                    Height = _config.BulletHeight,
                    DirX = nx,
                    DirY = ny,
                    WeaponId = weaponId,
                    FromPlayer = fromLocal,
                    OwnerPlayerId = ownerPlayerId,
                    Remote = isRemote,
                    TargetId = soft.Id
                });
            }
        }
    }

    private void ResolvePendingExplosions(TileMap map, IReadOnlyList<Npc> npcs, Player player)
    {
        if (_pendingExplosions.Count == 0)
            return;
        for (var i = 0; i < _pendingExplosions.Count; i++)
        {
            var e = _pendingExplosions[i];
            ResolveExplosion(e.X, e.Y, e.Radius, e.Damage, e.SelfDamageScale, e.WeaponId,
                e.OwnerPlayerId, e.IsRemote, e.FromAlly, map, npcs, player,
                ownerNpcId: e.OwnerNpcId, attackerTeam: e.TeamId);
        }

        _pendingExplosions.Clear();
    }

    private void ResolvePendingMelees(TileMap map, IReadOnlyList<Npc> npcs, Player player)
    {
        if (_pendingMelees.Count == 0)
            return;
        for (var i = 0; i < _pendingMelees.Count; i++)
            ResolveMelee(_pendingMelees[i], map, npcs, player);
        _pendingMelees.Clear();
    }

    private void ResolveMelee(PendingMelee m, TileMap map, IReadOnlyList<Npc> npcs, Player player)
    {
        var w = m.Weapon;
        var reach = w.Range;
        var minDot = MathF.Cos(Weapon.DegToRad(w.MeleeArcDegrees * 0.5f));
        var fromLocal = IsLocalOwner(m.OwnerPlayerId);
        var fromPlayer = m.OwnerPlayerId >= 0;
        var dealsNpc = AppliesNpcDamage && !m.IsRemote;

        bool InArc(float tx, float ty, float pad, out float dx, out float dy, out float dist)
        {
            dx = tx - m.FootX;
            dy = ty - m.FootY;
            dist = MathF.Sqrt(dx * dx + dy * dy);
            if (dist > reach + pad)
                return false;
            if (dist > 3f)
            {
                var dot = (dx * m.DirX + dy * m.DirY) / dist;
                if (dot < minDot)
                    return false;
            }

            return !FirstWall(map, m.FootX, m.FootY, tx, ty, out _, out _, out _, out _);
        }

        if (fromPlayer || m.FromAlly || ArenaRules is not null)
        {
            foreach (var npc in npcs)
            {
                if (npc.IsDead || ReferenceEquals(npc, m.Shooter))
                    continue;
                if (ArenaRules is not null)
                {
                    if (!ArenaCanHitTeam(m.TeamId, npc.ArenaTeam))
                        continue;
                    if (ArenaRules.IsBotInvulnerable?.Invoke(npc.Id) == true)
                        continue;
                }
                else if (npc.IsMissionAlly || (m.FromAlly && !npc.IsMissionEnemy))
                {
                    continue;
                }
                var cx = npc.X + Npc.BodyWidth * 0.5f;
                var cy = npc.Y + Npc.BodyHeight;
                if (!InArc(cx, cy, 7f, out var dx, out var dy, out var dist))
                    continue;

                var (nx, ny) = dist > 0.01f ? (dx / dist, dy / dist) : (m.DirX, m.DirY);
                var canKill = CanKill(npc);
                var meleeDmg = Math.Max(1, (int)MathF.Round(w.Damage * (ArenaRules?.DamageScale ?? 1f)));
                if (dealsNpc)
                {
                    npc.Health.Damage(meleeDmg, minHealth: canKill ? 0 : 1);
                    if (npc.IsDead)
                        npc.BodyDamage.TimeSinceDeath = 0f;
                    if (canKill && npc.Health.Max >= 20)
                    {
                        npc.BodyDamage.RecordHit(HitZone.Torso, meleeDmg, 8, 12, 3, (byte)_rng.Next(256),
                            bleedRate: w.BleedRate, bleedDuration: 8f);
                    }

                    var push = w.Knockback * (npc.IsDead ? _config.DeathKnockbackScale : 1f);
                    AddKnock(npc, nx * push, ny * push);
                }

                var killed = dealsNpc && npc.IsDead;
                _events.Add(new CombatEvent
                {
                    Kind = killed ? CombatEventKind.NpcKilled : CombatEventKind.NpcHit,
                    X = cx,
                    Y = cy,
                    Height = _config.BulletHeight,
                    DirX = nx,
                    DirY = ny,
                    WeaponId = w.Id,
                    Npc = npc,
                    FromPlayer = fromLocal,
                    Damage = m.IsRemote ? 0 : meleeDmg,
                    OwnerPlayerId = m.OwnerPlayerId,
                    OwnerNpcId = m.Shooter?.Id,
                    Remote = m.IsRemote,
                    HitZone = HitZone.Torso,
                    SpriteHitX = 8,
                    SpriteHitY = 12,
                    WoundSeverity = 3
                });
            }
        }

        var meleeCanHitPlayer = m.OwnerPlayerId != player.PlayerId && !m.FromAlly && !player.Health.IsDead && _playerInvulnerable <= 0f
            && (ArenaRules is null || ArenaCanHitTeam(m.TeamId, ArenaRules.LocalTeam));
        if (meleeCanHitPlayer)
        {
            var px = player.X + Player.BodyWidth * 0.5f;
            var py = player.Y + Player.BodyHeight;
            if (InArc(px, py, 7f, out var dx, out var dy, out var dist))
            {
                var (nx, ny) = dist > 0.01f ? (dx / dist, dy / dist) : (m.DirX, m.DirY);
                var meleeDmg = Math.Max(1, (int)MathF.Round(w.Damage * (ArenaRules?.DamageScale ?? 1f)));
                var deferred = ArenaRules?.DefersLocalDamage(m.IsRemote) == true;
                if (!deferred)
                {
                    player.Health.Damage(meleeDmg);
                    if (player.Health.Max >= 20)
                        player.BodyDamage.RecordHit(HitZone.Torso, meleeDmg, 8, 12, 3, (byte)_rng.Next(256), w.BleedRate, 6f);
                }
                if (!deferred)
                    _playerInvulnerable = ArenaRules is not null ? 0.12f : _config.PlayerInvulnerable;
                AddKnock(null, nx * _config.PlayerHitKnockback, ny * _config.PlayerHitKnockback);
                _events.Add(new CombatEvent
                {
                    Kind = player.Health.IsDead ? CombatEventKind.PlayerKilled : CombatEventKind.PlayerHit,
                    Deferred = deferred,
                    Player = player,
                    X = px,
                    Y = py,
                    Height = _config.BulletHeight,
                    DirX = nx,
                    DirY = ny,
                    WeaponId = w.Id,
                    FromPlayer = false,
                    Damage = meleeDmg,
                    OwnerPlayerId = m.OwnerPlayerId,
                    OwnerNpcId = m.Shooter?.Id,
                    Remote = m.IsRemote,
                    HitZone = HitZone.Torso,
                    SpriteHitX = 8,
                    SpriteHitY = 12,
                    WoundSeverity = 3,
                    Wound = WoundKind.Melee
                });
            }
        }

        if (!m.FromAlly)
        {
            foreach (var body in RemoteBodies)
            {
                if (body.SimId == m.OwnerPlayerId)
                    continue;
                if (ArenaRules is not null)
                {
                    var targetTeam = ArenaRules.RemotePlayerTeam?.Invoke(body.SimId) ?? 0;
                    if (!ArenaCanHitTeam(m.TeamId, targetTeam))
                        continue;
                }
                if (!InArc(body.FootX, body.FootY, 7f, out var dx, out var dy, out var dist))
                    continue;
                var (nx, ny) = dist > 0.01f ? (dx / dist, dy / dist) : (m.DirX, m.DirY);
                var meleeDmg = Math.Max(1, (int)MathF.Round(w.Damage * (ArenaRules?.DamageScale ?? 1f)));
                body.Damage?.RecordHit(HitZone.Torso, meleeDmg, 8, 12, 3, (byte)_rng.Next(256), 0f, 0f);
                _events.Add(new CombatEvent
                {
                    Kind = CombatEventKind.RemotePlayerHit,
                    X = body.FootX,
                    Y = body.FootY,
                    Height = _config.BulletHeight,
                    DirX = nx,
                    DirY = ny,
                    WeaponId = w.Id,
                    FromPlayer = fromLocal,
                    Damage = meleeDmg,
                    OwnerPlayerId = m.OwnerPlayerId,
                    OwnerNpcId = m.Shooter?.Id,
                    Remote = m.IsRemote,
                    HitZone = HitZone.Torso,
                    SpriteHitX = 8,
                    SpriteHitY = 12,
                    WoundSeverity = 3,
                    Wound = WoundKind.Melee,
                    TileId = body.SimId
                });
            }
        }

        if (fromPlayer)
        {
            foreach (var soft in SoftTargets)
            {
                var sx = soft.X + soft.W * 0.5f;
                var sy = soft.Y + soft.H * 0.5f;
                if (!InArc(sx, sy, 5f, out var dx, out var dy, out var dist))
                    continue;
                var (nx, ny) = dist > 0.01f ? (dx / dist, dy / dist) : (m.DirX, m.DirY);
                _events.Add(new CombatEvent
                {
                    Kind = CombatEventKind.SoftTargetHit,
                    X = sx,
                    Y = sy,
                    Height = _config.BulletHeight,
                    DirX = nx,
                    DirY = ny,
                    WeaponId = w.Id,
                    FromPlayer = fromLocal,
                    OwnerPlayerId = m.OwnerPlayerId,
                    Remote = m.IsRemote,
                    TargetId = soft.Id
                });
            }
        }
    }

    private readonly record struct Knock(Npc? Npc, float Vx, float Vy);
    private readonly record struct PendingMelee(
        float FootX, float FootY, float DirX, float DirY, Weapon Weapon,
        int OwnerPlayerId, Npc? Shooter, bool FromAlly, bool IsRemote, int TeamId = -1);
    private readonly record struct PendingExplosion(
        float X, float Y, float Radius, int Damage, float SelfDamageScale,
        string WeaponId, int OwnerPlayerId, string? OwnerNpcId, int TeamId, bool IsRemote, bool FromAlly);
}

/// <summary>Arena-specific combat rule overrides active only during an Arena match.</summary>
public sealed class ArenaCombatRules
{
    public int LocalTeam { get; set; }
    public bool FriendlyFire { get; set; }
    public bool HeadshotsOnly { get; set; }
    public float DamageScale { get; set; } = 1f;
    public Func<int, int>? RemotePlayerTeam { get; set; }
    public Func<string, bool>? IsBotInvulnerable { get; set; }
    public Func<int, int>? LocalPlayerArmorAbsorb { get; set; }
    /// <summary>
    /// Battle Royale rarity: scale of a shot's damage by shooter (player id, NPC id or null) and weapon id.
    /// Null = every gun at its listed damage.
    /// </summary>
    public Func<int, string?, string, float>? ShotDamageScale { get; set; }

    /// <summary>
    /// LAN: a replayed remote shot (or blast, or slash) that strikes the local player is shown but not dealt.
    /// Its shooter's machine already reported the hit to the host, which applies it once.
    /// </summary>
    public bool DeferRemoteHitsOnLocalPlayer { get; set; }

    /// <summary>LAN guest: the host owns this player's health. Every hit is shown and none is dealt here.</summary>
    public bool DeferAllHitsOnLocalPlayer { get; set; }

    public bool DefersLocalDamage(bool isRemote) => DeferAllHitsOnLocalPlayer || (DeferRemoteHitsOnLocalPlayer && isRemote);
}

/// <summary>Another player's avatar as a bullet target: their simulation id, foot point and facing (LAN).</summary>
/// <param name="Damage">The body as drawn here: hits seen on this machine mark it (its owner decides limbs).</param>
public readonly record struct RemoteBody(int SimId, float FootX, float FootY, Facing Facing = Facing.South,
    BodyDamageState? Damage = null);

/// <summary>
/// A hit on the local player that another machine decided (Arena LAN: the host confirmed it). The damage is
/// settled; this machine adds the wound, the lost limbs and the fall, because only it knows its body.
/// </summary>
/// <param name="HealthAfter">The host's health for this player after the hit; -1 when this machine owns health.</param>
/// <param name="OwnsHealth">This machine owns the player's health (the host's own body): bleeding and leg shock apply.</param>
public readonly record struct ConfirmedPlayerHit(
    int Damage,
    int HealthAfter,
    WoundKind Wound,
    HitZone Zone,
    byte SpriteX,
    byte SpriteY,
    float DirX,
    float DirY,
    string WeaponId,
    float Traveled,
    float BlastT,
    bool Direct,
    bool OwnsHealth);

/// <summary>A small hittable box on the ground (pixels, ground coordinates): a chicken. <see cref="Id"/> is the scene's.</summary>
public readonly record struct SoftTarget(int Id, float X, float Y, float W, float H);
