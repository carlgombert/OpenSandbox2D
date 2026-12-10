using FreeTown.Audio;
using FreeTown.Combat;
using FreeTown.Entities;
using FreeTown.World;
using Microsoft.Xna.Framework;

namespace FreeTown.Rendering.Fx;

public struct MuzzleFlash
{
    public float X, Y; // drawn position of the muzzle
    public float Angle;
    public float Life, MaxLife;
    public float Size;
    public bool Enemy;
}

public readonly record struct Splat(float X, float Y, int Seed, int Size);

/// <summary>Bullet hole on a facade: drawn position plus Y-sort key (ground point).</summary>
public readonly record struct WallHole(float X, float Y, float SortY, int Seed);

public sealed class Corpse
{
    public float Fall; // 0..1
    public int Dir;    // +1 fell east, −1 west
    public float Pool; // 0..1 growth
    public float Flash;
}

/// <summary>
/// Turns <see cref="CombatEvent"/>s into everything the player sees and hears: muzzle flashes, smoke,
/// casings, sparks, blood, hit flashes, corpses, bullet holes, hit-stop, camera trauma and sound.
/// </summary>
public sealed class CombatFx
{
    private const int MaxSplats = 420;
    private const int MaxHoles = 180;
    private const float CorpseFallTime = 0.38f;
    private const float PoolGrowTime = 5f;

    private readonly IReadOnlyDictionary<string, Weapon> _weapons;
    private readonly CombatConfig _config;
    private readonly ISfxSink? _sfx;
    private readonly Random _rng = new(3);
    private readonly Dictionary<Npc, float> _npcFlash = new();
    private readonly Dictionary<string, Corpse> _corpses = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<Npc, float> _npcRecoil = new();
    private readonly List<(float Delay, float X, float Y, float DirX, float DirY, string WeaponId)> _pendingCasings = new();
    private int _splatHead;
    private int _holeHead;
    private float _listenerX;
    private float _listenerY;

    public ParticleField Particles { get; } = new();
    public CameraFeel Camera { get; } = new();
    public List<MuzzleFlash> Flashes { get; } = new();
    public List<Splat> Splats { get; } = new();
    public List<WallHole> Holes { get; } = new();

    public float HitStop { get; private set; }
    public bool Frozen => HitStop > 0f;
    public float PlayerFlash { get; private set; }
    public float HurtVignette { get; private set; }
    public float HitMarker { get; private set; }
    public bool HitMarkerKill { get; private set; }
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

    public bool TryGetCorpse(Npc npc, out Corpse corpse) => _corpses.TryGetValue(npc.Id, out corpse!);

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

        Decay(_npcFlash, dt, 1f);
        Decay(_npcRecoil, dt, 14f, exponential: true);

        foreach (var c in _corpses.Values)
        {
            c.Fall = MathF.Min(1f, c.Fall + dt / CorpseFallTime);
            c.Pool = MathF.Min(1f, c.Pool + dt / PoolGrowTime);
            c.Flash = MathF.Max(0f, c.Flash - dt);
        }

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
        PlayerFlash = MathF.Max(0f, PlayerFlash - dt);
        HurtVignette = MathF.Max(0f, HurtVignette - dt * 1.4f);
    }

    /// <summary>Respawn: drop transient feedback, keep the scars on the town.</summary>
    public void ResetTransient()
    {
        Camera.Reset();
        Flashes.Clear();
        HitStop = 0f;
        PlayerFlash = 0f;
        HitMarker = 0f;
        GunRecoil = 0f;
        GunClimb = 0f;
        _pendingCasings.Clear();
    }

    /// <summary>Short-lived point lights for the lightmap: muzzle flashes and glowing rounds.</summary>
    public void CollectLights(List<LightDef> into, IReadOnlyList<Projectile> projectiles)
    {
        foreach (var f in Flashes)
        {
            var k = f.Life / f.MaxLife;
            var radius = MathF.Round((34f + 26f * f.Size) * (0.6f + 0.4f * k) / 4f) * 4f;
            into.Add(f.Enemy
                ? new LightDef(f.X, f.Y, radius, 1f, 0.55f, 0.4f, 1.5f * k)
                : new LightDef(f.X, f.Y, radius, 1f, 0.82f, 0.5f, 1.6f * k));
        }

        foreach (var p in projectiles)
        {
            if (!p.Alive || p.Pellet)
                continue;
            into.Add(p.FromPlayer
                ? new LightDef(p.X, p.Y - p.Height, 12f, 1f, 0.8f, 0.5f, 0.6f)
                : new LightDef(p.X, p.Y - p.Height, 12f, 1f, 0.4f, 0.35f, 0.6f));
        }
    }

    private void OnShot(in CombatEvent e)
    {
        if (!_weapons.TryGetValue(e.WeaponId, out var w))
            return;

        var angle = MathF.Atan2(e.DirY, e.DirX);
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
        var smoke = 2 + (int)MathF.Round(w.FlashSize * 1.5f);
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
        for (var i = 0; i < 2; i++)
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
        if (e.Npc is { } npc)
        {
            _npcFlash[npc] = killed ? 0.14f : 0.09f;
            if (killed && !_corpses.ContainsKey(npc.Id))
            {
                _corpses[npc.Id] = new Corpse
                {
                    Dir = MathF.Abs(e.DirX) > 0.2f ? MathF.Sign(e.DirX) >= 0 ? 1 : -1 : (_rng.Next(2) == 0 ? -1 : 1),
                    Flash = 0.12f
                };
            }
        }

        Blood(e.X, e.Y, e.Height, e.DirX, e.DirY, killed ? 22 : (w?.PelletCount > 1 ? 4 : 8), killed ? 1.4f : 1f);
        if (!e.FromPlayer)
        {
            // Another player's hit (LAN): blood and a thud, but no hit marker or hit-stop on this screen.
            Play("hit", 0.6f, e.X, e.Y);
            if (killed)
                Play("kill", 0.8f, e.X, e.Y);
            return;
        }

        HitMarker = killed ? 0.28f : 0.14f;
        HitMarkerKill = killed || (HitMarkerKill && HitMarker > 0f);
        HitStop = MathF.Max(HitStop, killed ? w?.KillHitStop ?? 0.06f : w?.HitStop ?? 0.02f);
        Camera.AddTrauma(killed ? _config.KillTrauma : 0.06f);
        Play("hit", 0.9f, e.X, e.Y);
        if (killed)
            Play("kill", 1f, e.X, e.Y);
    }

    /// <summary>A bullet struck another player's avatar (LAN). Their own machine takes the damage.</summary>
    private void OnRemotePlayerHit(in CombatEvent e)
    {
        Blood(e.X, e.Y, e.Height, e.DirX, e.DirY, 6, 1f);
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
        Blood(e.X, e.Y, e.Height, e.DirX, e.DirY, killed ? 18 : 7, 1f);
        Play("hurt", 1f);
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
