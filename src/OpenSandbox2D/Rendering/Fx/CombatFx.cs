using OpenSandbox2D.Audio;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.World;
using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Rendering.Fx;

public struct MuzzleFlash
{
    public float X, Y; // drawn position of the muzzle
    public float Angle;
    public float Life, MaxLife;
    public float Size;
    public bool Enemy;
}

public struct ExplosionFx
{
    public float X, Y, Height;
    public float Radius;
    public float Life, MaxLife;
}

public struct MeleeSlashFx
{
    public float X, Y, Height;
    public float Angle;
    public float ArcRad;
    public float Reach;
    public float Life, MaxLife;
}

public readonly record struct ScorchMark(float X, float Y, float Radius, int Seed);

public readonly record struct Splat(float X, float Y, int Seed, int Size);

/// <summary>Directional blood streak/smear on the ground from blast waves or skidding gibs.</summary>
public readonly record struct BloodStreak(float X, float Y, float DirX, float DirY, float Length, int Seed);

/// <summary>Bullet hole on a facade: drawn position plus Y-sort key (ground point).</summary>
public readonly record struct WallHole(float X, float Y, float SortY, int Seed);

/// <summary>Persistent crimson blood splatter + drip left on a wall/prop face when a limb or gib slams into it.</summary>
public readonly record struct WallBlood(float X, float Y, float SortY, byte Size, int Seed);

public sealed class Corpse
{
    public float Fall; // 0..1
    public int Dir;    // +1 fell east, −1 west
    public float Pool; // 0..1 growth
    public float Flash;
    /// <summary>True when blown apart by an explosive blast (no intact body drawn; only a blast gore pool).</summary>
    public bool Obliterated;
    /// <summary>Airborne height above ground (px) when blasted into the air by an explosion.</summary>
    public float Z;
    public float Vz;
    public float TumbleAngle;
    public float TumbleVel;
    public bool BlastLaunched;
    public float LastX, LastY;
}

/// <summary>
/// Chunky multi-pixel meat, bone/rib, organ, or skull gib with 3D gravity, wall bouncing
/// (leaving wall blood splatters), floor skids, and settling.
/// </summary>
public sealed class GoreGib
{
    public byte Kind; // 0=meat chunk, 1=rib/bone, 2=viscera/organ, 3=skull shard
    public float X, Y, Z;
    public float Vx, Vy, Vz;
    public float Angle;
    public float AngularVel;
    public byte Bounces;
    public bool Resting;
    public float TrailTimer;
    public int Seed;
}

/// <summary>A severed head, arm, or leg tumbling in 3/4 space, trailing blood until it settles on the ground.</summary>
public sealed class SeveredLimb
{
    public required string SpriteId { get; init; }
    public DismemberedParts Part { get; init; }
    public float X, Y, Z;
    public float Vx, Vy, Vz;
    public float Angle;
    public float AngularVel;
    public byte Bounces;
    public bool Resting;
    public float TrailTimer;
    public float Pool; // 0..1 growing blood puddle once landed
    public int Seed;
}

/// <summary>Pressurized arterial blood fountain pulsing out of a fresh neck/limb stump.</summary>
public sealed class ArterialSpurt
{
    public Npc? Npc;
    /// <summary>The player's own stump (follows them while alive, the corpse once dead).</summary>
    public Player? Player;
    public float FallbackX, FallbackY;
    public float Height;
    public float DirX, DirY;
    public float Life;
    public float PulseTimer;
}

/// <summary>
/// Turns <see cref="CombatEvent"/>s into everything the player sees and hears: muzzle flashes, smoke,
/// casings, sparks, blood, severed limbs, arterial spurts, hit flashes, corpses, bullet holes,
/// hit-stop, camera trauma and sound.
/// </summary>
public sealed class CombatFx
{
    private const int MaxSplats = 640;
    private const int MaxStreaks = 220;
    private const int MaxHoles = 180;
    private const int MaxWallBloods = 160;
    private const int MaxLimbs = 96;
    private const int MaxGibs = 160;
    private const int MaxScorches = 64;
    private const float CorpseFallTime = 0.38f;
    private const float PoolGrowTime = 5f;
    private const float LimbGravity = 315f;

    private readonly IReadOnlyDictionary<string, Weapon> _weapons;
    private readonly CombatConfig _config;
    private readonly ISfxSink? _sfx;
    private readonly Random _rng = new(3);
    private readonly Dictionary<Npc, float> _npcFlash = new();
    private readonly Dictionary<string, Corpse> _corpses = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<Npc, float> _npcRecoil = new();
    private readonly List<(float Delay, float X, float Y, float DirX, float DirY, string WeaponId)> _pendingCasings = new();
    private readonly List<ArterialSpurt> _spurts = new();
    private int _splatHead;
    private int _streakHead;
    private int _holeHead;
    private int _wallBloodHead;
    private int _limbHead;
    private int _gibHead;
    private int _scorchHead;
    private float _rocketTrailTimer;
    private float _listenerX;
    private float _listenerY;

    /// <summary>Optional world-space solid collision predicate (x, y in world px) for bouncing limbs &amp; gibs off walls.</summary>
    public Func<float, float, bool>? IsSolidWorld { get; set; }

    public ParticleField Particles { get; } = new();
    public CameraFeel Camera { get; } = new();
    public List<MuzzleFlash> Flashes { get; } = new();
    public List<ExplosionFx> Explosions { get; } = new();
    public List<MeleeSlashFx> Slashes { get; } = new();
    public List<ScorchMark> Scorches { get; } = new();
    public List<Splat> Splats { get; } = new();
    public List<BloodStreak> Streaks { get; } = new();
    public List<WallHole> Holes { get; } = new();
    public List<WallBlood> WallBloods { get; } = new();
    public List<SeveredLimb> Limbs { get; } = new();
    public List<GoreGib> Gibs { get; } = new();

    public float HitStop { get; private set; }
    public bool Frozen => HitStop > 0f;
    public float PlayerFlash { get; private set; }
    public float HurtVignette { get; private set; }
    public float HitMarker { get; private set; }
    public bool HitMarkerKill { get; private set; }
    public bool HitMarkerCrit { get; private set; }
    /// <summary>Player gun slide-back in px (springs to 0).</summary>
    public float GunRecoil { get; private set; }
    /// <summary>Player muzzle climb in radians (springs to 0).</summary>
    public float GunClimb { get; private set; }
    /// <summary>Seconds since the last weapon swap (gun swings in).</summary>
    public float SwapTime { get; private set; } = 1f;

    public CombatFx(IReadOnlyDictionary<string, Weapon> weapons, CombatConfig config, ISfxSink? sfx)
    {
        _weapons = weapons;
        _config = config;
        _sfx = sfx;
        Camera.MaxShake = config.ShakeMaxOffset;
        Camera.TraumaDecay = config.ShakeDecay;
        Particles.Landed += OnLanded;
    }

    public void SetListener(float x, float y)
    {
        _listenerX = x;
        _listenerY = y;
    }

    public float NpcFlash(Npc npc) => _npcFlash.TryGetValue(npc, out var f) ? f : 0f;
    public float NpcRecoil(Npc npc) => _npcRecoil.TryGetValue(npc, out var r) ? r : 0f;

    /// <summary>Corpse key of the local player's body.</summary>
    public const string PlayerBodyId = "__player";
    /// <summary>Sprite the local player is drawn with (dismembered limbs are cut from it).</summary>
    public string PlayerSpriteId { get; set; } = "player";

    public bool TryGetCorpse(Npc npc, out Corpse corpse) => _corpses.TryGetValue(npc.Id, out corpse!);
    public bool TryGetCorpse(string bodyId, out Corpse corpse) => _corpses.TryGetValue(bodyId, out corpse!);
    public void ClearCorpse(string npcId) => _corpses.Remove(npcId);

    /// <summary>Starts a plain fall for a body whose killing blow happened on another machine (a LAN player).</summary>
    public void EnsureCorpse(string bodyId, float footX, float footY)
    {
        if (_corpses.ContainsKey(bodyId))
            return;
        _corpses[bodyId] = new Corpse { Dir = _rng.Next(2) == 0 ? -1 : 1, Flash = 0.12f, LastX = footX, LastY = footY };
    }

    public void Handle(IReadOnlyList<CombatEvent> events)
    {
        foreach (var e in events)
            Handle(e);
    }

    public void Handle(in CombatEvent e)
    {
        switch (e.Kind)
        {
            case CombatEventKind.Shot:
                OnShot(e);
                break;
            case CombatEventKind.WallImpact:
                OnWallImpact(e);
                break;
            case CombatEventKind.Fizzle:
                Dust(e.X, e.Y, 0f, 1, Palette.Named("dust"));
                break;
            case CombatEventKind.NpcHit:
            case CombatEventKind.NpcKilled:
                OnNpcHit(e, e.Kind == CombatEventKind.NpcKilled);
                break;
            // A deferred hit (Arena LAN) waits for the host: its confirmation brings the blood, wound and limbs.
            case CombatEventKind.PlayerHit when e.Deferred:
            case CombatEventKind.PlayerKilled when e.Deferred:
                break;
            case CombatEventKind.PlayerHit:
            case CombatEventKind.PlayerKilled:
                OnPlayerHit(e, e.Kind == CombatEventKind.PlayerKilled);
                break;
            case CombatEventKind.RemotePlayerHit:
                OnRemotePlayerHit(e);
                break;
            case CombatEventKind.DryFire:
                Play("dry", 0.8f);
                break;
            case CombatEventKind.ReloadStarted:
                Play("reload_out", 0.7f);
                break;
            case CombatEventKind.ReloadFinished:
                Play("reload_in", 0.8f);
                Camera.Kick(0f, 1f, 1f);
                break;
            case CombatEventKind.WeaponSwitched:
                Play("switch", 0.7f);
                SwapTime = 0f;
                break;
            case CombatEventKind.BleedDrip:
                BleedDrip(e.X, e.Y, e.Height);
                break;
            case CombatEventKind.Explosion:
                OnExplosion(e);
                break;
            case CombatEventKind.MeleeSlash:
                OnMeleeSlash(e);
                break;
        }
    }

    public void Update(float dt)
    {
        if (dt <= 0f)
            return;

        if (HitStop > 0f)
        {
            // Freeze-frame: the world holds its breath, only the clock runs.
            HitStop = MathF.Max(0f, HitStop - dt);
            return;
        }

        Particles.Update(dt);

        for (var i = Flashes.Count - 1; i >= 0; i--)
        {
            var f = Flashes[i];
            f.Life -= dt;
            if (f.Life <= 0f)
                Flashes.RemoveAt(i);
            else
                Flashes[i] = f;
        }

        for (var i = Explosions.Count - 1; i >= 0; i--)
        {
            var ex = Explosions[i];
            ex.Life -= dt;
            if (ex.Life <= 0f)
                Explosions.RemoveAt(i);
            else
                Explosions[i] = ex;
        }

        for (var i = Slashes.Count - 1; i >= 0; i--)
        {
            var sl = Slashes[i];
            sl.Life -= dt;
            if (sl.Life <= 0f)
                Slashes.RemoveAt(i);
            else
                Slashes[i] = sl;
        }

        Decay(_npcFlash, dt, 1f);
        Decay(_npcRecoil, dt, 14f, exponential: true);

        foreach (var c in _corpses.Values)
        {
            c.Fall = MathF.Min(1f, c.Fall + dt / CorpseFallTime);
            c.Pool = MathF.Min(1f, c.Pool + dt / PoolGrowTime);
            c.Flash = MathF.Max(0f, c.Flash - dt);
            if (c.BlastLaunched && !c.Obliterated && (c.Z > 0f || c.Vz > 0f))
            {
                c.Vz -= LimbGravity * 1.05f * dt;
                c.Z += c.Vz * dt;
                c.TumbleAngle += c.TumbleVel * dt;
                if (c.Z <= 0f)
                {
                    c.Z = 0f;
                    if (c.Vz < -45f)
                    {
                        c.Vz = -c.Vz * 0.25f;
                        c.TumbleVel *= 0.35f;
                        AddSplat(new Splat(c.LastX, c.LastY, _rng.Next(), 3));
                        Play("limb_thud", 0.7f, c.LastX, c.LastY);
                    }
                    else
                    {
                        c.Vz = 0f;
                        c.TumbleVel = 0f;
                        c.BlastLaunched = false;
                    }
                }
            }
        }

        UpdateLimbs(dt);
        UpdateGibs(dt);
        UpdateSpurts(dt);

        for (var i = _pendingCasings.Count - 1; i >= 0; i--)
        {
            var p = _pendingCasings[i];
            p.Delay -= dt;
            if (p.Delay > 0f)
            {
                _pendingCasings[i] = p;
                continue;
            }

            _pendingCasings.RemoveAt(i);
            EjectCasing(p.X, p.Y, p.DirX, p.DirY, p.WeaponId);
        }

        GunRecoil *= MathF.Exp(-16f * dt);
        GunClimb *= MathF.Exp(-12f * dt);
        SwapTime += dt;
        HitMarker = MathF.Max(0f, HitMarker - dt);
        if (HitMarker <= 0f)
        {
            HitMarkerKill = false;
            HitMarkerCrit = false;
        }
        PlayerFlash = MathF.Max(0f, PlayerFlash - dt);
        HurtVignette = MathF.Max(0f, HurtVignette - dt * 1.4f);
    }

    /// <summary>Respawn: drop transient feedback, keep the scars on the town.</summary>
    public void ResetTransient()
    {
        Camera.Reset();
        Flashes.Clear();
        Explosions.Clear();
        Slashes.Clear();
        HitStop = 0f;
        PlayerFlash = 0f;
        HitMarker = 0f;
        HitMarkerKill = false;
        HitMarkerCrit = false;
        GunRecoil = 0f;
        GunClimb = 0f;
        _pendingCasings.Clear();
        _spurts.Clear();
    }

    /// <summary>Spawns smoke and ember trails behind airborne rockets.</summary>
    public void UpdateProjectiles(IReadOnlyList<Projectile> projectiles, float dt)
    {
        if (dt <= 0f || Frozen)
            return;
        _rocketTrailTimer -= dt;
        if (_rocketTrailTimer > 0f)
            return;
        _rocketTrailTimer = 0.022f;
        foreach (var p in projectiles)
        {
            if (!p.Alive || p.Kind != ProjectileKind.Rocket)
                continue;
            var sp = MathF.Max(1f, p.Speed);
            var bx = -p.Vx / sp;
            var by = -p.Vy / sp;
            Particles.Spawn(new Particle
            {
                Kind = ParticleKind.Smoke,
                X = p.X + bx * 4f + Rand(-1.5f, 1.5f),
                Y = p.Y + by * 4f + Rand(-1.5f, 1.5f),
                Z = p.Height,
                Vx = bx * Rand(12f, 28f) + Rand(-8f, 8f),
                Vy = by * Rand(12f, 28f) + Rand(-8f, 8f),
                Vz = Rand(4f, 12f),
                Gravity = -6f,
                Drag = 3f,
                Life = Rand(0.28f, 0.55f),
                MaxLife = 0.55f,
                Size = Rand(2f, 3.5f),
                Color = Pick("fog", "gunsmoke", "smog")
            });
            Particles.Spawn(new Particle
            {
                Kind = ParticleKind.Spark,
                X = p.X + bx * 3f,
                Y = p.Y + by * 3f,
                Z = p.Height,
                Vx = bx * Rand(35f, 75f) + Rand(-15f, 15f),
                Vy = by * Rand(35f, 75f) + Rand(-15f, 15f),
                Vz = Rand(-10f, 15f),
                Gravity = 160f,
                Drag = 4f,
                Life = Rand(0.08f, 0.16f),
                MaxLife = 0.16f,
                Size = 1f,
                Color = Palette.Named("amber")
            });
        }
    }

    /// <summary>Short-lived point lights for the lightmap: muzzle flashes, explosions and glowing rounds.</summary>
    public void CollectLights(List<LightDef> into, IReadOnlyList<Projectile> projectiles)
    {
        foreach (var f in Flashes)
        {
            var k = f.Life / f.MaxLife;
            var radius = MathF.Round((34f + 26f * f.Size) * (0.6f + 0.4f * k) / 4f) * 4f;
            into.Add(new LightDef(f.X, f.Y, radius, 1f, 0.82f, 0.5f, 1.6f * k));
        }

        foreach (var ex in Explosions)
        {
            var k = ex.Life / ex.MaxLife;
            var r = MathF.Round((ex.Radius * 2.1f) * (0.5f + 0.5f * k) / 4f) * 4f;
            into.Add(new LightDef(ex.X, ex.Y - ex.Height, MathF.Max(24f, r), 1f, 0.65f, 0.28f, 2.2f * k));
        }

        foreach (var p in projectiles)
        {
            if (!p.Alive || p.Pellet || p.Kind is ProjectileKind.Bolt or ProjectileKind.Blade)
                continue;
            if (p.Kind == ProjectileKind.Rocket)
                into.Add(new LightDef(p.X, p.Y - p.Height, 28f, 1f, 0.68f, 0.3f, 1.15f));
            else
                into.Add(new LightDef(p.X, p.Y - p.Height, 12f, 1f, 0.8f, 0.5f, 0.6f));
        }
    }

    private void OnShot(in CombatEvent e)
    {
        if (!_weapons.TryGetValue(e.WeaponId, out var w))
            return;

        var angle = MathF.Atan2(e.DirY, e.DirX);
        if (w.FlashSize > 0.01f)
        {
            Flashes.Add(new MuzzleFlash
            {
                X = e.X,
                Y = e.Y - e.Height,
                Angle = angle,
                Life = 0.065f,
                MaxLife = 0.065f,
                Size = w.FlashSize,
                Enemy = !e.FromPlayer
            });

            // Gun smoke curls off the muzzle.
            var smoke = 1 + (int)MathF.Round(w.FlashSize * 1.5f);
            for (var i = 0; i < smoke; i++)
            {
                Particles.Spawn(new Particle
                {
                    Kind = ParticleKind.Smoke,
                    X = e.X + e.DirX * Rand(1f, 4f),
                    Y = e.Y + e.DirY * Rand(1f, 4f),
                    Z = e.Height,
                    Vx = e.DirX * Rand(10f, 35f) + Rand(-6f, 6f),
                    Vy = e.DirY * Rand(10f, 35f) + Rand(-6f, 6f),
                    Vz = Rand(6f, 18f),
                    Gravity = -8f,
                    Drag = 3.5f,
                    Life = Rand(0.35f, 0.8f),
                    MaxLife = 0.8f,
                    Size = 1f,
                    Color = Pick("gunsmoke", "smog", "ash")
                });
            }

            // A couple of burning powder flecks.
            var sparkCount = w.FlashSize < 0.5f ? 1 : 2;
            for (var i = 0; i < sparkCount; i++)
            {
                var a = angle + Rand(-0.35f, 0.35f);
                var s = Rand(90f, 180f);
                Particles.Spawn(new Particle
                {
                    Kind = ParticleKind.Spark,
                    X = e.X,
                    Y = e.Y,
                    Z = e.Height,
                    Vx = MathF.Cos(a) * s,
                    Vy = MathF.Sin(a) * s,
                    Vz = Rand(-10f, 20f),
                    Gravity = 200f,
                    Drag = 6f,
                    Life = Rand(0.06f, 0.14f),
                    MaxLife = 0.14f,
                    Size = 1f,
                    Color = Palette.Named("lamplight")
                });
            }
        }

        if (w.Casing != "none")
        {
            var back = w.MuzzleLength * 0.6f;
            var bx = e.X - e.DirX * back;
            var by = e.Y - e.DirY * back;
            if (w.CasingDelay > 0f)
            {
                _pendingCasings.Add((w.CasingDelay, bx, by, e.DirX, e.DirY, w.Id));
                Play("pump", 0.8f, e.X, e.Y);
            }
            else
            {
                EjectCasing(bx, by, e.DirX, e.DirY, w.Id);
            }
        }

        if (e.FromPlayer)
        {
            Camera.AddTrauma(w.Trauma);
            Camera.Kick(-e.DirX, -e.DirY, w.Kick);
            GunRecoil = w.Recoil;
            GunClimb = Weapon.DegToRad(w.Climb);
            Play(w.Sound, 1f, e.X, e.Y);
        }
        else
        {
            if (e.Npc is { } shooter)
                _npcRecoil[shooter] = w.Recoil;
            Camera.AddTrauma(w.Trauma * Proximity(e.X, e.Y));
            Play(w.Sound, 1f, e.X, e.Y);
        }
    }

    private void OnMeleeSlash(in CombatEvent e)
    {
        var w = _weapons.TryGetValue(e.WeaponId, out var weapon) ? weapon : null;
        var angle = MathF.Atan2(e.DirY, e.DirX);
        Slashes.Add(new MeleeSlashFx
        {
            X = e.X,
            Y = e.Y,
            Height = e.Height,
            Angle = angle,
            ArcRad = Weapon.DegToRad(w?.MeleeArcDegrees ?? 90f),
            Reach = e.Radius > 0f ? e.Radius : (w?.Range ?? 24f),
            Life = 0.13f,
            MaxLife = 0.13f
        });

        var sound = !string.IsNullOrEmpty(w?.Sound) ? w!.Sound : "knife_slash";
        Play(sound, 0.9f, e.X, e.Y);
        if (e.FromPlayer)
        {
            Camera.Kick(e.DirX, e.DirY, w?.Kick ?? 1.8f);
            Camera.AddTrauma(w?.Trauma ?? 0.08f);
            GunRecoil = -(w?.Recoil ?? 4f); // lunge forward on knife swing
            GunClimb = Weapon.DegToRad(w?.Climb ?? 28f);
        }
        else if (e.Npc is { } shooter)
        {
            _npcRecoil[shooter] = -(w?.Recoil ?? 4f);
        }
    }

    private void OnExplosion(in CombatEvent e)
    {
        var radius = e.Radius > 0f ? e.Radius : 44f;
        Explosions.Add(new ExplosionFx
        {
            X = e.X,
            Y = e.Y,
            Height = e.Height,
            Radius = radius,
            Life = 0.42f,
            MaxLife = 0.42f
        });

        AddScorch(new ScorchMark(e.X, e.Y, radius * 0.48f, _rng.Next()));

        // Billowing blast smoke cloud.
        for (var i = 0; i < 16; i++)
        {
            var a = Rand(0f, MathF.Tau);
            var s = Rand(18f, radius * 1.9f);
            Particles.Spawn(new Particle
            {
                Kind = ParticleKind.Smoke,
                X = e.X + MathF.Cos(a) * Rand(0f, radius * 0.25f),
                Y = e.Y + MathF.Sin(a) * Rand(0f, radius * 0.18f),
                Z = e.Height + Rand(0f, 6f),
                Vx = MathF.Cos(a) * s,
                Vy = MathF.Sin(a) * s * 0.7f,
                Vz = Rand(18f, 55f),
                Gravity = -12f,
                Drag = 2.8f,
                Life = Rand(0.45f, 1.1f),
                MaxLife = 1.1f,
                Size = Rand(2.5f, 5f),
                Color = Pick("coal", "graphite", "gunsmoke", "ash")
            });
        }

        // High-energy sparks & shrapnel embers.
        for (var i = 0; i < 22; i++)
        {
            var a = Rand(0f, MathF.Tau);
            var s = Rand(70f, 230f);
            Particles.Spawn(new Particle
            {
                Kind = ParticleKind.Spark,
                X = e.X,
                Y = e.Y,
                Z = e.Height + Rand(0f, 4f),
                Vx = MathF.Cos(a) * s,
                Vy = MathF.Sin(a) * s * 0.75f,
                Vz = Rand(35f, 140f),
                Gravity = 290f,
                Drag = 2.5f,
                Life = Rand(0.18f, 0.48f),
                MaxLife = 0.48f,
                Size = 1f,
                Color = Palette.Named("signalyellow")
            });
        }

        // Flying dirt/concrete debris.
        for (var i = 0; i < 10; i++)
        {
            var a = Rand(0f, MathF.Tau);
            var s = Rand(30f, 110f);
            Particles.Spawn(new Particle
            {
                Kind = ParticleKind.Debris,
                X = e.X,
                Y = e.Y,
                Z = e.Height,
                Vx = MathF.Cos(a) * s,
                Vy = MathF.Sin(a) * s * 0.75f,
                Vz = Rand(55f, 135f),
                Gravity = 340f,
                Drag = 1.5f,
                Life = Rand(0.6f, 1.5f),
                MaxLife = 1.5f,
                Size = 1f,
                Color = Pick("coal", "stone", "soil", "ash")
            });
        }

        var prox = Proximity(e.X, e.Y);
        Camera.AddTrauma(Math.Clamp(0.95f * MathF.Max(0.25f, prox), 0f, 1f));
        Play("explosion", 1f, e.X, e.Y);
    }

    private void AddScorch(ScorchMark mark)
    {
        if (Scorches.Count < MaxScorches)
            Scorches.Add(mark);
        else
            Scorches[_scorchHead] = mark;
        _scorchHead = (_scorchHead + 1) % MaxScorches;
    }

    private void OnWallImpact(in CombatEvent e)
    {
        var nx = e.NormalX;
        var ny = e.NormalY;
        // Reflect the bullet off the face for the spark spray.
        var dot = e.DirX * nx + e.DirY * ny;
        var rx = e.DirX - 2f * dot * nx;
        var ry = e.DirY - 2f * dot * ny;
        var baseAngle = MathF.Atan2(ry, rx);
        var pellet = _weapons.TryGetValue(e.WeaponId, out var w) && w.PelletCount > 1;

        var sparks = pellet ? 2 : _rng.Next(4, 8);
        for (var i = 0; i < sparks; i++)
        {
            var a = baseAngle + Rand(-0.9f, 0.9f);
            var s = Rand(60f, 170f);
            Particles.Spawn(new Particle
            {
                Kind = ParticleKind.Spark,
                X = e.X,
                Y = e.Y,
                Z = e.Height + Rand(-1f, 1f),
                Vx = MathF.Cos(a) * s,
                Vy = MathF.Sin(a) * s,
                Vz = Rand(10f, 70f),
                Gravity = 320f,
                Drag = 3f,
                Life = Rand(0.12f, 0.32f),
                MaxLife = 0.32f,
                Size = 1f,
                Color = Palette.White
            });
        }

        var material = e.TileId >= 0 ? TileColors.ForId(e.TileId) : Palette.Named("stone");
        var chips = pellet ? 1 : _rng.Next(2, 5);
        for (var i = 0; i < chips; i++)
        {
            var a = baseAngle + Rand(-0.7f, 0.7f);
            var s = Rand(25f, 70f);
            Particles.Spawn(new Particle
            {
                Kind = ParticleKind.Debris,
                X = e.X,
                Y = e.Y,
                Z = e.Height,
                Vx = MathF.Cos(a) * s,
                Vy = MathF.Sin(a) * s,
                Vz = Rand(20f, 60f),
                Gravity = 300f,
                Drag = 1.5f,
                Life = Rand(1.5f, 3f),
                MaxLife = 3f,
                Size = 1f,
                Color = i == 0 ? PaletteShadeDarker(material) : material
            });
        }

        Dust(e.X + nx * 2f, e.Y + ny * 2f, e.Height, pellet ? 1 : 3, Palette.Named("dust"));

        var seed = _rng.Next();
        AddHole(new WallHole(e.X, e.Y - e.Height, e.Y + 0.3f, seed));
        Play("impact", pellet ? 0.45f : 0.7f, e.X, e.Y);
    }

    private void OnNpcHit(in CombatEvent e, bool killed)
    {
        var w = _weapons.TryGetValue(e.WeaponId, out var weapon) ? weapon : null;
        var isExplosive = (w?.IsExplosive == true) || string.Equals(e.WeaponId, "mortar", StringComparison.OrdinalIgnoreCase);
        var blastPower = isExplosive ? Math.Clamp(e.Radius > 0f ? e.Radius : 0.7f, 0.2f, 1f) : 0f;
        var obliterated = (e.Severed & DismemberedParts.Obliterated) != 0;

        if (e.Npc is { } npc)
        {
            if (killed)
            {
                _npcFlash[npc] = 0.14f;
                StartCorpse(npc.Id, e, obliterated || npc.BodyDamage.IsObliterated, isExplosive, blastPower);
            }
            else if (e.PostMortem && _corpses.TryGetValue(npc.Id, out var corpse))
            {
                corpse.Flash = 0.08f;
                if (obliterated || npc.BodyDamage.IsObliterated)
                    corpse.Obliterated = true;
            }
            else
            {
                _npcFlash[npc] = 0.09f;
            }

            if (e.Severed != DismemberedParts.None)
                OnDismember(BodyRef.Of(npc), npc, null, e, isExplosive, blastPower);
        }

        var isBleedDeath = killed && string.IsNullOrEmpty(e.WeaponId);
        var isBlunt = string.Equals(e.WeaponId, "thrown", StringComparison.OrdinalIgnoreCase);
        if (isBlunt)
            Dust(e.X, e.Y, e.Height, 4, Palette.Named("dust"));
        else
            SprayGore(e, w, killed, obliterated, isExplosive, blastPower, isBleedDeath);
        if (!e.FromPlayer || isBleedDeath)
        {
            if (!isBleedDeath && !isBlunt)
            {
                Play("hit", 0.6f, e.X, e.Y);
                if (e.Severed != DismemberedParts.None)
                    Play("dismember", 0.75f, e.X, e.Y);
            }
            if (killed)
                Play("kill", 0.8f, e.X, e.Y);
            return;
        }

        HitMarker = killed ? 0.30f : e.Critical ? 0.22f : 0.14f;
        HitMarkerKill = killed || (HitMarkerKill && HitMarker > 0f);
        HitMarkerCrit = e.Critical || (HitMarkerCrit && HitMarker > 0f);
        var dismemberStop = obliterated ? 0.085f : e.Severed != DismemberedParts.None ? 0.055f : 0f;
        HitStop = MathF.Max(HitStop, MathF.Max(dismemberStop, killed ? w?.KillHitStop ?? 0.06f : w?.HitStop ?? 0.02f));
        Camera.AddTrauma(obliterated ? 0.45f : killed ? _config.KillTrauma : e.Severed != DismemberedParts.None ? 0.24f : e.Critical ? 0.12f : 0.06f);
        if (!isBlunt)
            Play("hit", 0.9f, e.X, e.Y);
        if (e.Critical)
            Play("headshot", 0.95f, e.X, e.Y);
        if (e.Severed != DismemberedParts.None)
            Play("dismember", 1f, e.X, e.Y);
        if (killed)
            Play("kill", 1f, e.X, e.Y);
    }

    /// <summary>Blood and flying gore for a hit body: same tiers for NPCs and players.</summary>
    private void SprayGore(in CombatEvent e, Weapon? w, bool killed, bool obliterated, bool isExplosive, float blastPower, bool isBleedDeath)
    {
        if (isExplosive && (killed || obliterated || e.Severed != DismemberedParts.None))
        {
            // Catastrophic explosive gore: red mist cloud, massive radial blood spray, chunky flying gibs, and ground blood streaks!
            var intensity = obliterated ? MathF.Max(0.85f, blastPower) : blastPower;
            RedMistCloud(e.X, e.Y, e.Height, intensity);
            Blood(e.X, e.Y, e.Height, e.DirX, e.DirY, obliterated ? 42 : 26, 1.95f * intensity);
            // 360-degree radial blood spray from the blast epicenter
            RadialBloodBurst(e.X, e.Y, e.Height, obliterated ? 34 : 18, 1.65f * intensity);
            SpawnExplosiveGibs(e.X, e.Y, e.Height, e.DirX, e.DirY, obliterated ? 26 : 14, intensity, includeSkull: obliterated || e.HeadPopped);
            SpawnRadialBloodStreaks(e.X, e.Y, e.DirX, e.DirY, obliterated ? 12 : 6, intensity);
            GoreBurst(e.X, e.Y, e.Height, e.DirX, e.DirY, obliterated ? 18 : 10, 1.85f, includeSkull: obliterated || e.HeadPopped);
            Play("gore_gib", obliterated ? 1.0f : 0.8f, e.X, e.Y);
        }
        else
        {
            var bloodCount = isBleedDeath ? 12
                : e.HeadPopped ? 34
                : e.Severed != DismemberedParts.None ? 28
                : killed ? 22
                : e.Critical ? 14
                : (w?.PelletCount > 1 ? 5 : 9);
            var bloodForce = e.HeadPopped ? 1.75f
                : e.Severed != DismemberedParts.None ? 1.55f
                : killed ? 1.4f
                : e.Critical ? 1.25f
                : 1f;
            Blood(e.X, e.Y, e.Height, e.DirX, e.DirY, bloodCount, bloodForce);

            // Visible flying gore/flesh chunks on heavy hits, headshots, shotguns, and dismemberments.
            if (e.HeadPopped)
                HeadBurst(e);
            else if (e.LimbBurst)
                LimbBurst(e);
            else if (e.Severed != DismemberedParts.None)
                GoreBurst(e.X, e.Y, e.Height, e.DirX, e.DirY, 8, 1.25f, includeSkull: (e.Severed & DismemberedParts.Head) != 0);
            else if (e.WoundSeverity >= 3 || (killed && (w?.GorePower ?? 1f) >= 1.35f))
                GoreBurst(e.X, e.Y, e.Height, e.DirX, e.DirY, 4, 1f, includeSkull: false);
            else if (e.Critical)
                GoreBurst(e.X, e.Y, e.Height, e.DirX, e.DirY, 3, 0.9f, includeSkull: false);
        }
    }

    /// <summary>
    /// A head blown apart (bolt-action or point-blank shotgun headshot): exit spray along the shot, a ring of blood,
    /// a fine red mist, skull and meat chunks bouncing off walls, and streaks fanned across the ground behind.
    /// </summary>
    private void HeadBurst(in CombatEvent e)
    {
        Blood(e.X, e.Y, e.Height, e.DirX, e.DirY, 44, 2.1f);
        RadialBloodBurst(e.X, e.Y, e.Height, 22, 1.2f);
        RedMistCloud(e.X, e.Y, e.Height, 0.45f);
        SpawnExplosiveGibs(e.X, e.Y, e.Height, e.DirX, e.DirY, 11, 0.7f, includeSkull: true);
        GoreBurst(e.X, e.Y, e.Height, e.DirX, e.DirY, 16, 1.7f, includeSkull: true);
        SpawnRadialBloodStreaks(e.X, e.Y, e.DirX, e.DirY, 6, 0.8f);
        Play("gore_gib", 0.85f, e.X, e.Y);
    }

    /// <summary>A limb burst by a heavy round: no clean limb flies, it comes apart in chunks and a hard spray.</summary>
    private void LimbBurst(in CombatEvent e)
    {
        Blood(e.X, e.Y, e.Height, e.DirX, e.DirY, 36, 1.8f);
        RadialBloodBurst(e.X, e.Y, e.Height, 12, 0.95f);
        RedMistCloud(e.X, e.Y, e.Height, 0.2f);
        SpawnExplosiveGibs(e.X, e.Y, e.Height, e.DirX, e.DirY, 8, 0.55f, includeSkull: false);
        GoreBurst(e.X, e.Y, e.Height, e.DirX, e.DirY, 10, 1.4f, includeSkull: false);
        SpawnRadialBloodStreaks(e.X, e.Y, e.DirX, e.DirY, 4, 0.65f);
        Play("gore_gib", 0.7f, e.X, e.Y);
    }

    private void StartCorpse(string bodyId, in CombatEvent e, bool obliterated, bool isExplosive, float blastPower)
    {
        var dir = MathF.Abs(e.DirX) > 0.2f ? MathF.Sign(e.DirX) >= 0 ? 1 : -1 : (_rng.Next(2) == 0 ? -1 : 1);
        var corpse = new Corpse
        {
            Dir = dir,
            Flash = 0.12f,
            Obliterated = obliterated,
            LastX = e.X,
            LastY = e.Y
        };
        // Non-obliterated blast kills violently launch the ruined corpse into the air!
        if (isExplosive && !corpse.Obliterated && blastPower >= 0.25f)
        {
            corpse.BlastLaunched = true;
            corpse.Z = 3f;
            corpse.Vz = Rand(70f, 125f) * (0.65f + 0.5f * blastPower);
            corpse.TumbleVel = dir * Rand(7f, 14f);
        }

        _corpses[bodyId] = corpse;
    }

    private static readonly DismemberedParts[] SeverableParts =
    {
        DismemberedParts.Head,
        DismemberedParts.LeftArm,
        DismemberedParts.RightArm,
        DismemberedParts.LeftLeg,
        DismemberedParts.RightLeg,
        DismemberedParts.TorsoShredded
    };

    private void OnDismember(BodyRef body, Npc? npc, Player? player, in CombatEvent e, bool isExplosive, float blastPower)
    {
        var mask = e.Severed;
        var obliterated = (mask & DismemberedParts.Obliterated) != 0;
        var footX = body.FootX;
        var footY = body.FootY;
        var blastAngle = MathF.Atan2(e.DirY, e.DirX);

        foreach (var part in SeverableParts)
        {
            if ((mask & part) == 0)
                continue;
            // Only launch the torn torso chunk as a flying sprite when obliterated!
            if (part == DismemberedParts.TorsoShredded && !obliterated)
                continue;
            // a burst head or limb leaves no piece to fly, but the stump still pumps
            var burst = (part == DismemberedParts.Head && e.HeadPopped) ||
                        (part != DismemberedParts.Head && part != DismemberedParts.TorsoShredded && e.LimbBurst);
            if (burst)
            {
                if (!obliterated)
                    AddStumpSpurt(npc, player, footX, footY, part, e, life: part == DismemberedParts.Head ? 3.2f : 2.4f);
                continue;
            }

            var z = part switch
            {
                DismemberedParts.Head => 18f,
                DismemberedParts.LeftArm or DismemberedParts.RightArm => 11f,
                DismemberedParts.LeftLeg or DismemberedParts.RightLeg => 5f,
                _ => 12f
            };

            float launchAngle;
            float launchSpeed;
            float vz;
            float spin;
            if (isExplosive)
            {
                // Explosive radial scatter: biased along blast vector, fanned wide across 360° when obliterated
                var fan = obliterated ? Rand(-MathF.PI, MathF.PI) : Rand(-1.35f, 1.35f);
                launchAngle = blastAngle + fan;
                var power = 0.75f + 0.65f * blastPower;
                launchSpeed = (part == DismemberedParts.TorsoShredded ? Rand(65f, 130f) : Rand(95f, 205f)) * power;
                vz = (part == DismemberedParts.Head ? Rand(125f, 215f) : Rand(95f, 185f)) * power;
                spin = (_rng.Next(2) == 0 ? 1f : -1f) * Rand(14f, 28f);
            }
            else
            {
                launchAngle = blastAngle + Rand(-0.55f, 0.55f);
                launchSpeed = part == DismemberedParts.Head ? Rand(58f, 112f) : Rand(45f, 92f);
                vz = part == DismemberedParts.Head ? Rand(85f, 130f) : Rand(60f, 105f);
                spin = (_rng.Next(2) == 0 ? 1f : -1f) * Rand(9f, 18f);
            }

            AddLimb(new SeveredLimb
            {
                SpriteId = body.SpriteId,
                Part = part,
                X = footX + Rand(-3f, 3f),
                Y = footY + Rand(-2f, 2f),
                Z = z,
                Vx = MathF.Cos(launchAngle) * launchSpeed,
                Vy = MathF.Sin(launchAngle) * launchSpeed * 0.82f,
                Vz = vz,
                Angle = Rand(0f, MathF.Tau),
                AngularVel = spin,
                Seed = _rng.Next()
            });

            // Pulsing arterial blood fountain on non-obliterated stumps
            if (!obliterated && part != DismemberedParts.TorsoShredded)
                AddStumpSpurt(npc, player, footX, footY, part, e, life: part == DismemberedParts.Head ? 2.6f : 1.9f);
        }
    }

    private void AddStumpSpurt(Npc? npc, Player? player, float footX, float footY, DismemberedParts part, in CombatEvent e, float life)
    {
        _spurts.Add(new ArterialSpurt
        {
            Npc = npc,
            Player = player,
            FallbackX = footX,
            FallbackY = footY,
            Height = part switch
            {
                DismemberedParts.Head => 13f,
                DismemberedParts.LeftArm or DismemberedParts.RightArm => 11f,
                _ => 5f
            },
            DirX = e.DirX,
            DirY = e.DirY,
            Life = life,
            PulseTimer = 0.04f
        });
    }

    private void UpdateLimbs(float dt)
    {
        for (var i = 0; i < Limbs.Count; i++)
        {
            var limb = Limbs[i];
            if (limb.Resting)
            {
                limb.Pool = MathF.Min(1f, limb.Pool + dt / 3.5f);
                continue;
            }

            limb.Vz -= LimbGravity * dt;
            var drag = MathF.Exp(-0.85f * dt);
            limb.Vx *= drag;
            limb.Vy *= drag;

            var nextX = limb.X + limb.Vx * dt;
            var nextY = limb.Y + limb.Vy * dt;
            if (IsSolidWorld is not null)
            {
                var hitWall = false;
                if (IsSolidWorld(nextX, limb.Y))
                {
                    limb.Vx = -limb.Vx * 0.45f;
                    limb.AngularVel *= -0.6f;
                    nextX = limb.X;
                    hitWall = true;
                }
                if (IsSolidWorld(nextX, nextY))
                {
                    limb.Vy = -limb.Vy * 0.45f;
                    limb.AngularVel *= -0.6f;
                    nextY = limb.Y;
                    hitWall = true;
                }
                if (hitWall)
                {
                    AddWallBlood(new WallBlood(nextX, nextY - Math.Clamp(limb.Z, 2f, 16f), nextY + 0.4f, 3, _rng.Next()));
                    AddSplat(new Splat(nextX, nextY, _rng.Next(), 2));
                    Play("limb_thud", 0.72f, nextX, nextY);
                }
            }

            limb.X = nextX;
            limb.Y = nextY;
            limb.Z += limb.Vz * dt;
            limb.Angle += limb.AngularVel * dt;

            // Shed blood droplets while tumbling through the air -> feeds into real ground splats!
            limb.TrailTimer -= dt;
            if (limb.TrailTimer <= 0f)
            {
                limb.TrailTimer = 0.036f;
                Particles.Spawn(new Particle
                {
                    Kind = ParticleKind.Blood,
                    X = limb.X,
                    Y = limb.Y,
                    Z = MathF.Max(1f, limb.Z),
                    Vx = limb.Vx * 0.25f + Rand(-14f, 14f),
                    Vy = limb.Vy * 0.25f + Rand(-14f, 14f),
                    Vz = Rand(4f, 22f),
                    Gravity = 300f,
                    Drag = 1.4f,
                    Life = 1.5f,
                    MaxLife = 1.5f,
                    Size = 1f,
                    Color = Pick("blood", "crimson", "oxblood")
                });
            }

            if (limb.Z > 0f)
                continue;

            limb.Z = 0f;
            var hSpeed = MathF.Sqrt(limb.Vx * limb.Vx + limb.Vy * limb.Vy);
            if (hSpeed > 28f)
                AddStreak(new BloodStreak(limb.X, limb.Y, limb.Vx / hSpeed, limb.Vy / hSpeed, MathF.Min(14f, hSpeed * 0.09f), _rng.Next()));
            AddSplat(new Splat(limb.X, limb.Y, _rng.Next(), _rng.Next(2, 4)));
            if (limb.Bounces == 0)
                Play("limb_thud", 0.72f, limb.X, limb.Y);

            if (limb.Bounces < 3 && limb.Vz < -28f)
            {
                limb.Bounces++;
                limb.Vz = -limb.Vz * 0.42f;
                limb.Vx *= 0.56f;
                limb.Vy *= 0.56f;
                limb.AngularVel *= 0.58f;
            }
            else
            {
                limb.Resting = true;
                limb.Vx = limb.Vy = limb.Vz = 0f;
                limb.AngularVel = 0f;
            }
        }
    }

    private void UpdateGibs(float dt)
    {
        for (var i = 0; i < Gibs.Count; i++)
        {
            var g = Gibs[i];
            if (g.Resting)
                continue;

            g.Vz -= LimbGravity * 1.08f * dt;
            var drag = MathF.Exp(-0.9f * dt);
            g.Vx *= drag;
            g.Vy *= drag;

            var nextX = g.X + g.Vx * dt;
            var nextY = g.Y + g.Vy * dt;
            if (IsSolidWorld is not null)
            {
                var hitWall = false;
                if (IsSolidWorld(nextX, g.Y))
                {
                    g.Vx = -g.Vx * 0.42f;
                    g.AngularVel *= -0.6f;
                    nextX = g.X;
                    hitWall = true;
                }
                if (IsSolidWorld(nextX, nextY))
                {
                    g.Vy = -g.Vy * 0.42f;
                    g.AngularVel *= -0.6f;
                    nextY = g.Y;
                    hitWall = true;
                }
                if (hitWall)
                {
                    AddWallBlood(new WallBlood(nextX, nextY - Math.Clamp(g.Z, 2f, 15f), nextY + 0.35f, (byte)(g.Kind == 0 ? 2 : 1), _rng.Next()));
                    AddSplat(new Splat(nextX, nextY, _rng.Next(), 1));
                }
            }

            g.X = nextX;
            g.Y = nextY;
            g.Z += g.Vz * dt;
            g.Angle += g.AngularVel * dt;

            g.TrailTimer -= dt;
            if (g.TrailTimer <= 0f)
            {
                g.TrailTimer = 0.055f;
                Particles.Spawn(new Particle
                {
                    Kind = ParticleKind.Blood,
                    X = g.X,
                    Y = g.Y,
                    Z = MathF.Max(1f, g.Z),
                    Vx = g.Vx * 0.2f + Rand(-10f, 10f),
                    Vy = g.Vy * 0.2f + Rand(-10f, 10f),
                    Vz = Rand(2f, 16f),
                    Gravity = 310f,
                    Drag = 1.4f,
                    Life = 1.2f,
                    MaxLife = 1.2f,
                    Size = 1f,
                    Color = Pick("blood", "crimson", "oxblood")
                });
            }

            if (g.Z > 0f)
                continue;

            g.Z = 0f;
            var hSpeed = MathF.Sqrt(g.Vx * g.Vx + g.Vy * g.Vy);
            if (hSpeed > 34f && g.Bounces == 0)
                AddStreak(new BloodStreak(g.X, g.Y, g.Vx / hSpeed, g.Vy / hSpeed, MathF.Min(10f, hSpeed * 0.07f), _rng.Next()));
            AddSplat(new Splat(g.X, g.Y, _rng.Next(), _rng.Next(1, 3)));

            if (g.Bounces < 2 && g.Vz < -30f)
            {
                g.Bounces++;
                g.Vz = -g.Vz * 0.36f;
                g.Vx *= 0.48f;
                g.Vy *= 0.48f;
                g.AngularVel *= 0.5f;
            }
            else
            {
                g.Resting = true;
                g.Vx = g.Vy = g.Vz = 0f;
                g.AngularVel = 0f;
            }
        }
    }

    private void RedMistCloud(float x, float y, float height, float intensity)
    {
        var count = (int)(10 + 12 * intensity);
        for (var i = 0; i < count; i++)
        {
            var a = Rand(0f, MathF.Tau);
            var s = Rand(16f, 68f) * (0.6f + 0.6f * intensity);
            Particles.Spawn(new Particle
            {
                Kind = ParticleKind.Smoke,
                X = x + MathF.Cos(a) * Rand(0f, 7f),
                Y = y + MathF.Sin(a) * Rand(0f, 5f),
                Z = height + Rand(0f, 8f),
                Vx = MathF.Cos(a) * s,
                Vy = MathF.Sin(a) * s * 0.72f,
                Vz = Rand(10f, 42f),
                Gravity = -6f,
                Drag = 3.2f,
                Life = Rand(0.45f, 1.05f),
                MaxLife = 1.05f,
                Size = Rand(2.2f, 4.8f),
                Color = Pick("blood", "crimson", "oxblood", "maroon")
            });
        }
    }

    private void RadialBloodBurst(float x, float y, float height, int count, float force)
    {
        for (var i = 0; i < count; i++)
        {
            var a = Rand(0f, MathF.Tau);
            var s = Rand(38f, 165f) * force;
            Particles.Spawn(new Particle
            {
                Kind = ParticleKind.Blood,
                X = x + Rand(-3f, 3f),
                Y = y + Rand(-2f, 2f),
                Z = height + Rand(-2f, 5f),
                Vx = MathF.Cos(a) * s,
                Vy = MathF.Sin(a) * s * 0.8f,
                Vz = Rand(40f, 145f) * force,
                Gravity = 310f,
                Drag = 1.25f,
                Life = 1.8f,
                MaxLife = 1.8f,
                Size = i % 3 == 0 ? 2f : 1f,
                Color = Pick("crimson", "blood", "oxblood", "signalred")
            });
        }
    }

    private void SpawnExplosiveGibs(float x, float y, float height, float dirX, float dirY, int count, float intensity, bool includeSkull)
    {
        var baseAngle = MathF.Atan2(dirY, dirX);
        for (var i = 0; i < count; i++)
        {
            var a = i % 3 == 0 ? baseAngle + Rand(-1.1f, 1.1f) : Rand(0f, MathF.Tau);
            var speed = Rand(60f, 185f) * (0.7f + 0.55f * intensity);
            byte kind = includeSkull && i < 2 ? (byte)3
                : i % 4 == 0 ? (byte)1
                : i % 3 == 0 ? (byte)2
                : (byte)0;
            AddGib(new GoreGib
            {
                Kind = kind,
                X = x + Rand(-3f, 3f),
                Y = y + Rand(-2f, 2f),
                Z = height + Rand(0f, 6f),
                Vx = MathF.Cos(a) * speed,
                Vy = MathF.Sin(a) * speed * 0.8f,
                Vz = Rand(85f, 215f) * (0.7f + 0.5f * intensity),
                Angle = Rand(0f, MathF.Tau),
                AngularVel = (_rng.Next(2) == 0 ? 1f : -1f) * Rand(12f, 26f),
                Seed = _rng.Next()
            });
        }
    }

    private void SpawnRadialBloodStreaks(float x, float y, float dirX, float dirY, int count, float intensity)
    {
        var baseAngle = MathF.Atan2(dirY, dirX);
        for (var i = 0; i < count; i++)
        {
            var a = i < count / 2 ? baseAngle + Rand(-1.2f, 1.2f) : Rand(0f, MathF.Tau);
            var dist = Rand(3f, 14f) * intensity;
            var dx = MathF.Cos(a);
            var dy = MathF.Sin(a);
            AddStreak(new BloodStreak(
                x + dx * dist,
                y + dy * dist * 0.7f,
                dx,
                dy * 0.7f,
                Rand(7f, 18f) * (0.65f + 0.5f * intensity),
                _rng.Next()));
        }
    }

    private void AddStreak(BloodStreak s)
    {
        if (Streaks.Count < MaxStreaks) Streaks.Add(s);
        else Streaks[_streakHead] = s;
        _streakHead = (_streakHead + 1) % MaxStreaks;
    }

    private void AddWallBlood(WallBlood wb)
    {
        if (WallBloods.Count < MaxWallBloods) WallBloods.Add(wb);
        else WallBloods[_wallBloodHead] = wb;
        _wallBloodHead = (_wallBloodHead + 1) % MaxWallBloods;
    }

    private void AddGib(GoreGib gib)
    {
        if (Gibs.Count < MaxGibs) Gibs.Add(gib);
        else Gibs[_gibHead] = gib;
        _gibHead = (_gibHead + 1) % MaxGibs;
    }

    private void UpdateSpurts(float dt)
    {
        for (var i = _spurts.Count - 1; i >= 0; i--)
        {
            var sp = _spurts[i];
            sp.Life -= dt;
            if (sp.Life <= 0f)
            {
                _spurts.RemoveAt(i);
                continue;
            }

            sp.PulseTimer -= dt;
            if (sp.PulseTimer > 0f)
                continue;

            sp.PulseTimer = 0.13f;
            var x = sp.Npc is { } npc ? npc.X + Npc.BodyWidth / 2f
                : sp.Player is { } pl ? pl.X + Player.BodyWidth / 2f
                : sp.FallbackX;
            var y = sp.Npc is { } npc2 ? npc2.Y + Npc.BodyHeight
                : sp.Player is { } pl2 ? pl2.Y + Player.BodyHeight
                : sp.FallbackY;
            var bodyId = sp.Npc is { IsDead: true } ? sp.Npc.Id
                : sp.Player is { Health.IsDead: true } ? PlayerBodyId
                : null;
            var fallen = bodyId is not null && _corpses.TryGetValue(bodyId, out var corpse) ? corpse.Fall : 0f;
            var dir = bodyId is not null && _corpses.TryGetValue(bodyId, out var corpse2) ? corpse2.Dir : 1;
            var sx = x + dir * fallen * 11f;
            var sy = y;
            var sz = sp.Height * (1f - fallen * 0.85f) + 1.5f;

            var strength = Math.Clamp(sp.Life / 2.2f, 0.25f, 1f);
            var drops = 2 + (int)(strength * 3f);
            var sprayAngle = fallen > 0.5f ? (dir > 0 ? 0f : MathF.PI) : MathF.Atan2(sp.DirY, sp.DirX);
            for (var k = 0; k < drops; k++)
            {
                var a = sprayAngle + Rand(-0.75f, 0.75f);
                var speed = Rand(18f, 58f) * strength;
                Particles.Spawn(new Particle
                {
                    Kind = ParticleKind.Blood,
                    X = sx,
                    Y = sy,
                    Z = sz,
                    Vx = MathF.Cos(a) * speed,
                    Vy = MathF.Sin(a) * speed,
                    Vz = Rand(24f, 62f) * strength,
                    Gravity = 310f,
                    Drag = 1.2f,
                    Life = 1.8f,
                    MaxLife = 1.8f,
                    Size = 1f,
                    Color = Pick("crimson", "blood", "signalred", "oxblood")
                });
            }
        }
    }

    private void GoreBurst(float x, float y, float height, float dirX, float dirY, int count, float force, bool includeSkull)
    {
        var baseAngle = MathF.Atan2(dirY, dirX);
        for (var i = 0; i < count; i++)
        {
            var a = baseAngle + Rand(-1.05f, 1.05f);
            var s = Rand(32f, 110f) * force;
            var isBone = includeSkull && i % 4 == 0;
            Particles.Spawn(new Particle
            {
                Kind = ParticleKind.Gore,
                X = x + Rand(-2f, 2f),
                Y = y + Rand(-1f, 1f),
                Z = height + Rand(-2f, 3f),
                Vx = MathF.Cos(a) * s,
                Vy = MathF.Sin(a) * s,
                Vz = Rand(28f, 88f) * force,
                Gravity = 320f,
                Drag = 1.1f,
                Life = Rand(16f, 28f),
                MaxLife = 28f,
                Size = i % 3 == 0 ? 2f : 1f,
                Spin = Rand(0f, 1f),
                Color = isBone ? Pick("bone", "ivory") : Pick("oxblood", "blood", "crimson", "maroon", "salmon")
            });
        }
    }

    private void BleedDrip(float x, float y, float height)
    {
        for (var i = 0; i < 2; i++)
        {
            Particles.Spawn(new Particle
            {
                Kind = ParticleKind.Blood,
                X = x + Rand(-3f, 3f),
                Y = y + Rand(-1f, 1f),
                Z = height + Rand(-2f, 2f),
                Vx = Rand(-7f, 7f),
                Vy = Rand(-5f, 5f),
                Vz = Rand(-4f, 6f),
                Gravity = 260f,
                Drag = 1.5f,
                Life = 1.2f,
                MaxLife = 1.2f,
                Size = 1f,
                Color = Pick("blood", "oxblood", "crimson")
            });
        }
    }

    private void AddLimb(SeveredLimb limb)
    {
        if (Limbs.Count < MaxLimbs)
        {
            Limbs.Add(limb);
            return;
        }

        Limbs[_limbHead] = limb;
        _limbHead = (_limbHead + 1) % MaxLimbs;
    }

    /// <summary>
    /// Another player's body (LAN) as their own machine reports it: <paramref name="severed"/> just came off and/or
    /// they just <paramref name="died"/>. Limbs fly, gore sprays and the body falls, as on their screen.
    /// </summary>
    public void ShowRemoteBodyWound(BodyRef body, DismemberedParts severed, bool died, float dirX, float dirY, string weaponId)
    {
        if (severed == DismemberedParts.None && !died)
            return;
        var w = _weapons.TryGetValue(weaponId, out var weapon) ? weapon : null;
        var isExplosive = (w?.IsExplosive == true) || string.Equals(weaponId, "mortar", StringComparison.OrdinalIgnoreCase);
        var obliterated = (severed & DismemberedParts.Obliterated) != 0;
        var blastPower = isExplosive ? (obliterated ? 1f : 0.7f) : 0f;
        var e = new CombatEvent
        {
            Kind = CombatEventKind.RemotePlayerHit,
            X = body.FootX,
            Y = body.FootY,
            Height = _config.BulletHeight,
            DirX = dirX,
            DirY = dirY,
            WeaponId = weaponId,
            Remote = true,
            Severed = severed,
            WoundSeverity = 3
        };
        if (died)
            StartCorpse(body.Id, e, obliterated || body.Damage.IsObliterated, isExplosive, blastPower);
        if (severed != DismemberedParts.None)
        {
            OnDismember(body, null, null, e, isExplosive, blastPower);
            Play("dismember", 0.8f, e.X, e.Y);
        }
        SprayGore(e, w, died, obliterated, isExplosive, blastPower, isBleedDeath: false);
    }

    /// <summary>A bullet struck another player's avatar (LAN). Their own machine takes the damage.</summary>
    private void OnRemotePlayerHit(in CombatEvent e)
    {
        var w = _weapons.TryGetValue(e.WeaponId, out var weapon) ? weapon : null;
        SprayGore(e, w, killed: false, obliterated: false, isExplosive: false, blastPower: 0f, isBleedDeath: false);
        Play("hit", e.FromPlayer ? 0.9f : 0.6f, e.X, e.Y);
        if (e.FromPlayer)
            HitMarker = 0.14f;
    }

    private void OnPlayerHit(in CombatEvent e, bool killed)
    {
        PlayerFlash = 0.18f;
        HurtVignette = 1f;
        HitStop = MathF.Max(HitStop, _config.PlayerHitStop * (killed ? 2f : 1f));
        Camera.AddTrauma(_config.PlayerHitTrauma * (killed ? 1.6f : 1f));
        Camera.Kick(e.DirX, e.DirY, 4f);

        // the player's body takes exactly the gore an NPC's would
        var w = _weapons.TryGetValue(e.WeaponId, out var weapon) ? weapon : null;
        var isExplosive = (w?.IsExplosive == true) || string.Equals(e.WeaponId, "mortar", StringComparison.OrdinalIgnoreCase);
        var blastPower = isExplosive ? Math.Clamp(e.Radius > 0f ? e.Radius : 0.7f, 0.2f, 1f) : 0f;
        var obliterated = (e.Severed & DismemberedParts.Obliterated) != 0;
        if (e.Player is { } player)
        {
            if (killed)
                StartCorpse(PlayerBodyId, e, obliterated || player.BodyDamage.IsObliterated, isExplosive, blastPower);
            if (e.Severed != DismemberedParts.None)
                OnDismember(BodyRef.Of(player, PlayerSpriteId), null, player, e, isExplosive, blastPower);
        }

        var isBleedDeath = killed && string.IsNullOrEmpty(e.WeaponId);
        var isBlunt = string.Equals(e.WeaponId, "thrown", StringComparison.OrdinalIgnoreCase);
        if (isBlunt)
            Dust(e.X, e.Y, e.Height, 4, Palette.Named("dust"));
        else
            SprayGore(e, w, killed, obliterated, isExplosive, blastPower, isBleedDeath);
        Play("hurt", 1f);
        if (e.Severed != DismemberedParts.None)
            Play("dismember", 1f, e.X, e.Y);
    }

    private void EjectCasing(float x, float y, float dirX, float dirY, string weaponId)
    {
        var shell = _weapons.TryGetValue(weaponId, out var w) && w.Casing == "shell";
        // Eject to the gun's right side and a little back, popping up.
        var side = dirX >= 0f ? 1f : -1f;
        var perpX = -dirY * side;
        var perpY = dirX * side;
        var s = Rand(28f, 55f);
        Particles.Spawn(new Particle
        {
            Kind = shell ? ParticleKind.Shell : ParticleKind.Casing,
            X = x,
            Y = y,
            Z = _config.BulletHeight + 1f,
            Vx = perpX * s - dirX * Rand(8f, 22f) + Rand(-6f, 6f),
            Vy = perpY * s - dirY * Rand(8f, 22f) + Rand(-6f, 6f),
            Vz = Rand(55f, 90f),
            Gravity = 380f,
            Drag = 0.8f,
            Life = shell ? 40f : 30f,
            MaxLife = shell ? 40f : 30f,
            Size = 1f,
            Spin = Rand(0f, 1f),
            Color = shell ? Palette.Named("shirt") : Palette.Named("brass")
        });
    }

    private void Blood(float x, float y, float height, float dirX, float dirY, int count, float force)
    {
        var baseAngle = MathF.Atan2(dirY, dirX);
        for (var i = 0; i < count; i++)
        {
            // Most spray exits along the bullet; a few drops kick back toward the shooter.
            var back = i % 5 == 4;
            var a = baseAngle + (back ? MathF.PI : 0f) + Rand(-0.65f, 0.65f);
            var s = Rand(25f, 105f) * force * (back ? 0.5f : 1f);
            Particles.Spawn(new Particle
            {
                Kind = ParticleKind.Blood,
                X = x,
                Y = y,
                Z = height + Rand(-3f, 3f),
                Vx = MathF.Cos(a) * s,
                Vy = MathF.Sin(a) * s,
                Vz = Rand(0f, 55f),
                Gravity = 300f,
                Drag = 1.2f,
                Life = 2f,
                MaxLife = 2f,
                Size = 1f,
                Color = Pick("blood", "blood", "crimson", "maroon")
            });
        }
    }

    /// <summary>A running footfall: a small puff thrown back from the foot, against the direction of travel.</summary>
    public void FootDust(float footX, float footY, float dirX, float dirY)
    {
        var color = Palette.Named("dust");
        for (var i = 0; i < 3; i++)
        {
            Particles.Spawn(new Particle
            {
                Kind = ParticleKind.Dust,
                X = footX + Rand(-2f, 2f),
                Y = footY + Rand(-0.5f, 0.5f),
                Z = 0.5f,
                Vx = -dirX * Rand(10f, 22f) + Rand(-6f, 6f),
                Vy = -dirY * Rand(6f, 14f) + Rand(-3f, 3f),
                Vz = Rand(3f, 9f),
                Gravity = -3f,
                Drag = 5f,
                Life = Rand(0.22f, 0.4f),
                MaxLife = 0.4f,
                Size = 1f,
                Color = color
            });
        }
    }

    private void Dust(float x, float y, float z, int count, Color color)
    {
        for (var i = 0; i < count; i++)
        {
            Particles.Spawn(new Particle
            {
                Kind = ParticleKind.Dust,
                X = x + Rand(-1.5f, 1.5f),
                Y = y + Rand(-1f, 1f),
                Z = z,
                Vx = Rand(-14f, 14f),
                Vy = Rand(-8f, 8f),
                Vz = Rand(2f, 12f),
                Gravity = -4f,
                Drag = 4f,
                Life = Rand(0.25f, 0.5f),
                MaxLife = 0.5f,
                Size = 1f,
                Color = color
            });
        }
    }

    private void OnLanded(Particle p)
    {
        switch (p.Kind)
        {
            case ParticleKind.Blood:
                AddSplat(new Splat(p.X, p.Y, _rng.Next(), _rng.Next(0, 3)));
                break;
            case ParticleKind.Gore:
                AddSplat(new Splat(p.X, p.Y, _rng.Next(), _rng.Next(1, 3)));
                break;
            case ParticleKind.Casing:
                Play("casing", 0.35f, p.X, p.Y);
                break;
            case ParticleKind.Shell:
                Play("shell", 0.4f, p.X, p.Y);
                break;
        }
    }

    private void AddSplat(Splat s)
    {
        if (Splats.Count < MaxSplats)
        {
            Splats.Add(s);
            return;
        }

        Splats[_splatHead] = s;
        _splatHead = (_splatHead + 1) % MaxSplats;
    }

    private void AddHole(WallHole h)
    {
        if (Holes.Count < MaxHoles)
        {
            Holes.Add(h);
            return;
        }

        Holes[_holeHead] = h;
        _holeHead = (_holeHead + 1) % MaxHoles;
    }

    private void Play(string id, float volume, float x, float y)
    {
        if (_sfx is null)
            return;
        var pan = Math.Clamp((x - _listenerX) / 220f, -1f, 1f) * 0.7f;
        _sfx.Play(id, volume * MathF.Max(0.2f, Proximity(x, y)), pan);
    }

    private void Play(string id, float volume) => _sfx?.Play(id, volume);

    /// <summary>1 at the listener, fading to 0 at ~420 px.</summary>
    private float Proximity(float x, float y)
    {
        var dx = x - _listenerX;
        var dy = y - _listenerY;
        var d = MathF.Sqrt(dx * dx + dy * dy);
        return Math.Clamp(1f - d / 420f, 0f, 1f);
    }

    private static void Decay(Dictionary<Npc, float> timers, float dt, float rate, bool exponential = false)
    {
        if (timers.Count == 0)
            return;
        foreach (var key in timers.Keys.ToList())
        {
            var v = exponential ? timers[key] * MathF.Exp(-rate * dt) : timers[key] - dt * rate;
            if (v <= 0.01f)
                timers.Remove(key);
            else
                timers[key] = v;
        }
    }

    private Color Pick(params string[] names) => Palette.Named(names[_rng.Next(names.Length)]);

    private float Rand(float min, float max) => min + (float)_rng.NextDouble() * (max - min);

    /// <summary>Nearest darker palette color for chip shading.</summary>
    private static Color PaletteShadeDarker(Color c)
    {
        Color best = c;
        var bestScore = float.MaxValue;
        var target = new Vector3(c.R * 0.7f, c.G * 0.7f, c.B * 0.7f);
        foreach (var p in Palette.All)
        {
            var d = Vector3.DistanceSquared(new Vector3(p.R, p.G, p.B), target);
            if (d < bestScore)
            {
                bestScore = d;
                best = p;
            }
        }

        return best;
    }
}
