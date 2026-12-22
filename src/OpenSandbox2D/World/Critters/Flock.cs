namespace OpenSandbox2D.World.Critters;

public enum CritterMode
{
    /// <summary>Standing, pecking at the ground.</summary>
    Peck,
    /// <summary>Strolling somewhere, back toward the yard if it has strayed.</summary>
    Wander,
    /// <summary>Running from the player, zigzagging, getting tired.</summary>
    Flee,
    /// <summary>Out of breath (or cornered with nowhere to go): slow, and easy to grab.</summary>
    Winded,
    /// <summary>Caught or shot.</summary>
    Gone
}

/// <summary>One animal of a <see cref="Flock"/>. Positions are tiles, at its feet.</summary>
public sealed class Critter
{
    public Critter(int id, string variant, float x, float y)
    {
        Id = id;
        Variant = variant;
        X = x;
        Y = y;
    }

    public int Id { get; }
    public string Variant { get; }
    public float X { get; internal set; }
    public float Y { get; internal set; }
    public CritterMode Mode { get; internal set; } = CritterMode.Peck;
    public bool FacingLeft { get; internal set; }
    public bool Moving { get; internal set; }
    /// <summary>1 fresh .. 0 out of breath.</summary>
    public float Stamina01 { get; internal set; } = 1f;
    /// <summary>Seconds left of a sideways flap out of a corner.</summary>
    public float Flap { get; internal set; }
    /// <summary>A running clock for its animation frames.</summary>
    public float Anim { get; internal set; }
    public bool Alive => Mode != CritterMode.Gone;

    /// <summary>Put it somewhere (a scene placing it, a test setting up a chase).</summary>
    public void PlaceAt(float x, float y)
    {
        X = x;
        Y = y;
    }

    internal float Timer;
    internal float DirX;
    internal float DirY;
    internal float Zig;
    internal float ZigTimer;
    internal float FlapX;
    internal float FlapY;
}

/// <summary>Moves something from (x, y) by (dx, dy) tiles, stopping at walls; returns where it ends up.</summary>
public delegate (float X, float Y) CritterMove(float x, float y, float dx, float dy);

/// <summary>
/// A flock of chickens (or whatever <see cref="FlockDef"/> says): pure logic. They peck and wander about their area,
/// bolt from a player who gets close, zigzag, tire, and flap sideways along a wall when one stops them. A tired or
/// cornered one is slow and can be grabbed (<see cref="TryCatch"/>); a shot one is just gone (<see cref="Shoot"/>).
/// </summary>
public sealed class Flock
{
    /// <summary>Seconds a critter stays winded once it runs out of breath.</summary>
    public const float WindedSeconds = 1.6f;

    /// <summary>Getting its breath back takes this many times longer than losing it.</summary>
    public const float RecoverFactor = 1.6f;

    /// <summary>A running critter calms down only this many scare radii from the player.</summary>
    public const float SafeFactor = 1.7f;

    private const float FlapSeconds = 0.35f;
    private readonly List<Critter> _critters = new();
    private readonly Random _rng;

    public Flock(FlockDef def, int seed, Func<float, float, bool>? walkable = null)
    {
        Def = def;
        _rng = new Random(seed);
        for (var i = 0; i < def.Count; i++)
        {
            var (x, y) = SpawnPoint(walkable);
            _critters.Add(new Critter(i, def.Variants[i % def.Variants.Count], x, y)
            {
                FacingLeft = _rng.Next(2) == 0,
                Timer = 0.4f + (float)_rng.NextDouble() * 2f,
                Anim = (float)_rng.NextDouble() * 3f
            });
        }
    }

    public FlockDef Def { get; }
    public IReadOnlyList<Critter> Critters => _critters;
    public int Left => _critters.Count(c => c.Alive);

    private (float X, float Y) SpawnPoint(Func<float, float, bool>? walkable)
    {
        for (var tries = 0; tries < 40; tries++)
        {
            var x = Def.AreaX + (float)_rng.NextDouble() * Def.AreaW;
            var y = Def.AreaY + (float)_rng.NextDouble() * Def.AreaH;
            if (walkable is null || walkable(x, y))
                return (x, y);
        }

        return (Def.CenterX, Def.CenterY);
    }

    /// <summary>Advance every live critter. (px, py) is the player's centre in tiles.</summary>
    public void Update(float dt, float px, float py, bool sprinting, CritterMove move)
    {
        if (dt <= 0f)
            return;
        foreach (var c in _critters)
        {
            if (c.Alive)
                Step(c, dt, px, py, sprinting, move);
        }
    }

    private float Rand(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

    private void Step(Critter c, float dt, float px, float py, bool sprinting, CritterMove move)
    {
        c.Anim += dt;
        c.Flap = MathF.Max(0f, c.Flap - dt);
        var ax = c.X - px;
        var ay = c.Y - py;
        var d = MathF.Sqrt(ax * ax + ay * ay);
        if (d < 0.001f)
        {
            ax = _rng.Next(2) == 0 ? -1f : 1f;
            ay = 0f;
            d = 1f;
        }

        ax /= d;
        ay /= d;
        var scare = sprinting ? Def.ScareSprint : Def.Scare;
        var threatened = d < scare;
        var safe = d > scare * SafeFactor;                 // once running, it keeps going till it's well clear

        // breath: running costs it, anything else gives it back (slower)
        c.Stamina01 = c.Mode == CritterMode.Flee
            ? MathF.Max(0f, c.Stamina01 - dt / Def.StaminaSeconds)
            : MathF.Min(1f, c.Stamina01 + dt / (Def.StaminaSeconds * RecoverFactor));

        switch (c.Mode)
        {
            case CritterMode.Winded:
                c.Timer -= dt;
                if (c.Timer <= 0f)
                    Calm(c, CritterMode.Peck);
                break;
            case CritterMode.Flee when c.Stamina01 <= 0f:
                c.Mode = CritterMode.Winded;
                c.Timer = WindedSeconds;
                break;
            case CritterMode.Flee when safe:
                Calm(c, CritterMode.Wander, ax, ay);      // trots on a little, then settles
                break;
            case CritterMode.Peck or CritterMode.Wander when threatened && c.Stamina01 > 0.15f:
                c.Mode = CritterMode.Flee;
                c.ZigTimer = 0f;
                break;
            case CritterMode.Peck or CritterMode.Wander:
                c.Timer -= dt;
                if (c.Timer <= 0f)
                    Calm(c, c.Mode == CritterMode.Peck ? CritterMode.Wander : CritterMode.Peck);
                break;
        }

        float dx, dy, speed;
        switch (c.Mode)
        {
            case CritterMode.Flee:
                c.ZigTimer -= dt;
                if (c.ZigTimer <= 0f)
                {
                    c.Zig = Rand(-0.9f, 0.9f);
                    c.ZigTimer = Rand(0.22f, 0.45f);
                }

                dx = ax - ay * c.Zig;
                dy = ay + ax * c.Zig;
                speed = Def.RunSpeed * (0.45f + 0.55f * c.Stamina01);
                break;
            case CritterMode.Winded or CritterMode.Peck or CritterMode.Wander when threatened:
                (dx, dy, speed) = (ax, ay, Def.WalkSpeed * 1.6f);   // too puffed to run: waddles off
                break;
            case CritterMode.Wander:
                (dx, dy, speed) = (c.DirX, c.DirY, Def.WalkSpeed);
                break;
            default:
                (dx, dy, speed) = (0f, 0f, 0f);
                break;
        }

        if (c.Flap > 0f)
        {
            (dx, dy) = (c.FlapX, c.FlapY);
            speed = MathF.Max(speed, Def.WalkSpeed) * 1.25f;
        }

        var len = MathF.Sqrt(dx * dx + dy * dy);
        if (speed <= 0f || len < 0.001f)
        {
            c.Moving = false;
            return;
        }

        dx /= len;
        dy /= len;
        var want = speed * dt;
        var (nx, ny) = move(c.X, c.Y, dx * want, dy * want);
        var got = MathF.Sqrt((nx - c.X) * (nx - c.X) + (ny - c.Y) * (ny - c.Y));
        if (c.Mode == CritterMode.Flee && c.Flap <= 0f && got < want * 0.35f)
            Cornered(c, dx, dy, move);
        c.X = nx;
        c.Y = ny;
        c.Moving = got > 0.0005f;
        if (MathF.Abs(dx) > 0.15f)
            c.FacingLeft = dx < 0f;
    }

    /// <summary>Running into something: flap off sideways along it, or, if both ways are shut, cower.</summary>
    private void Cornered(Critter c, float dx, float dy, CritterMove move)
    {
        var first = _rng.Next(2) == 0 ? 1f : -1f;
        foreach (var s in new[] { first, -first })
        {
            var fx = -dy * s;
            var fy = dx * s;
            var (tx, ty) = move(c.X, c.Y, fx * 0.3f, fy * 0.3f);
            if ((tx - c.X) * (tx - c.X) + (ty - c.Y) * (ty - c.Y) > 0.04f)
            {
                c.FlapX = fx;
                c.FlapY = fy;
                c.Flap = FlapSeconds;
                return;
            }
        }

        c.Mode = CritterMode.Winded;
        c.Timer = WindedSeconds;
    }

    private void Calm(Critter c, CritterMode mode, float hintX = 0f, float hintY = 0f)
    {
        c.Mode = mode;
        if (mode == CritterMode.Peck)
        {
            c.Timer = Rand(0.8f, 2.6f);
            return;
        }

        c.Timer = Rand(0.6f, 1.6f);
        var a = Rand(0f, MathF.Tau);
        var (dx, dy) = (MathF.Cos(a), MathF.Sin(a));
        if (hintX != 0f || hintY != 0f)
            (dx, dy) = (hintX + dx * 0.3f, hintY + dy * 0.3f);
        else if (!Def.InArea(c.X, c.Y))
        {
            var tx = Def.CenterX - c.X;
            var ty = Def.CenterY - c.Y;
            var tl = MathF.Max(0.001f, MathF.Sqrt(tx * tx + ty * ty));
            (dx, dy) = (tx / tl + dx * 0.35f, ty / tl + dy * 0.35f);   // stray ones head home
        }

        var l = MathF.Max(0.001f, MathF.Sqrt(dx * dx + dy * dy));
        c.DirX = dx / l;
        c.DirY = dy / l;
    }

    /// <summary>The nearest live critter within reach of (px, py), or null.</summary>
    public Critter? InReach(float px, float py)
    {
        Critter? best = null;
        var bestD = Def.Reach * Def.Reach;
        foreach (var c in _critters)
        {
            if (!c.Alive)
                continue;
            var d = (c.X - px) * (c.X - px) + (c.Y - py) * (c.Y - py);
            if (d <= bestD)
            {
                best = c;
                bestD = d;
            }
        }

        return best;
    }

    /// <summary>Grab the nearest one in reach. Null if none is.</summary>
    public Critter? TryCatch(float px, float py)
    {
        if (InReach(px, py) is not { } c)
            return null;
        c.Mode = CritterMode.Gone;
        c.Moving = false;
        return c;
    }

    /// <summary>Couldn't keep it (bag full): it wriggles free, fresh and running.</summary>
    public void Release(Critter c)
    {
        if (c.Alive)
            return;
        c.Mode = CritterMode.Flee;
        c.Stamina01 = 1f;
        c.ZigTimer = 0f;
    }

    /// <summary>Put a lifted critter back onto the ground at (<paramref name="tileX"/>, <paramref name="tileY"/>), fleeing.</summary>
    public Critter? ReleaseAt(int id, float tileX, float tileY, bool fleeing = true)
    {
        var c = _critters.FirstOrDefault(x => x.Id == id);
        if (c is null)
            return null;
        c.X = tileX;
        c.Y = tileY;
        c.Mode = fleeing ? CritterMode.Flee : CritterMode.Wander;
        c.Stamina01 = 1f;
        c.ZigTimer = 0f;
        c.Flap = fleeing ? FlapSeconds : 0f;
        c.Timer = 1f;
        return c;
    }

    /// <summary>Remove a live critter by id so someone can hold and throw it. Null if not found or already gone.</summary>
    public Critter? TakeById(int id)
    {
        var c = _critters.FirstOrDefault(x => x.Id == id && x.Alive);
        if (c is null)
            return null;
        c.Mode = CritterMode.Gone;
        c.Moving = false;
        return c;
    }

    /// <summary>Spawn an extra loose critter at (<paramref name="tileX"/>, <paramref name="tileY"/>) (console / thrown chicken).</summary>
    public Critter SpawnAt(float tileX, float tileY, string? variant = null, bool fleeing = false)
    {
        var nextId = _critters.Count == 0 ? 0 : _critters.Max(x => x.Id) + 1;
        var v = string.IsNullOrWhiteSpace(variant)
            ? Def.Variants[nextId % Def.Variants.Count]
            : variant;
        var c = new Critter(nextId, v, tileX, tileY)
        {
            Mode = fleeing ? CritterMode.Flee : CritterMode.Peck,
            FacingLeft = _rng.Next(2) == 0,
            Timer = 0.6f,
            Stamina01 = 1f,
            Flap = fleeing ? FlapSeconds : 0f
        };
        _critters.Add(c);
        return c;
    }

    /// <summary>A bullet found critter <paramref name="id"/>. False if it was already gone.</summary>
    public bool Shoot(int id)
    {
        var c = _critters.FirstOrDefault(x => x.Id == id && x.Alive);
        if (c is null)
            return false;
        c.Mode = CritterMode.Gone;
        c.Moving = false;
        return true;
    }
}
