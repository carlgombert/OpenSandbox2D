using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Rendering.Fx;

public enum ParticleKind : byte
{
    /// <summary>Hot metal: glows, streaks, dies on the ground.</summary>
    Spark,
    /// <summary>Droplet: lands and becomes a ground splat.</summary>
    Blood,
    /// <summary>Gun smoke: rises, swells, fades.</summary>
    Smoke,
    /// <summary>Wall chips: tumble, rest briefly, fade.</summary>
    Debris,
    /// <summary>Spent brass: bounces, rests for a long time.</summary>
    Casing,
    /// <summary>Spent shotgun shell: like brass, bigger and duller.</summary>
    Shell,
    /// <summary>Impact puff: spreads low and fades.</summary>
    Dust,
    /// <summary>Flesh/bone gore chunk: arcs, bounces with a blood splat, rests on ground.</summary>
    Gore
}

/// <summary>
/// One particle in 3/4 space: X/Y on the ground, Z height above it. Drawn at (X, Y − Z).
/// </summary>
public struct Particle
{
    public ParticleKind Kind;
    public float X, Y, Z;
    public float Vx, Vy, Vz;
    public float Life, MaxLife;
    public Color Color;
    public float Size;
    public float Gravity;
    public float Drag;
    public byte Bounces;
    public bool Resting;
    public float Spin;

    public readonly float Age01 => MaxLife <= 0f ? 1f : 1f - Life / MaxLife;
}

/// <summary>Fixed-capacity particle pool with 3/4-view ground bounce. No allocation per frame.</summary>
public sealed class ParticleField
{
    private readonly Particle[] _items;
    private int _count;

    /// <summary>Raised when a droplet lands (blood → splat) or brass first hits the ground (tink).</summary>
    public event Action<Particle>? Landed;

    public ParticleField(int capacity = 2048) => _items = new Particle[capacity];

    public int Count => _count;
    public ReadOnlySpan<Particle> Items => _items.AsSpan(0, _count);

    public void Spawn(in Particle p)
    {
        if (_count < _items.Length)
        {
            _items[_count++] = p;
            return;
        }

        // Full: recycle the oldest-looking resting particle, else drop the new one.
        for (var i = 0; i < _count; i++)
        {
            if (_items[i].Resting)
            {
                _items[i] = p;
                return;
            }
        }
    }

    public void Clear() => _count = 0;

    public void Update(float dt)
    {
        if (dt <= 0f)
            return;

        for (var i = _count - 1; i >= 0; i--)
        {
            ref var p = ref _items[i];
            p.Life -= dt;
            if (p.Life <= 0f)
            {
                RemoveAt(i);
                continue;
            }

            if (p.Resting)
                continue;

            if (p.Drag > 0f)
            {
                var k = MathF.Exp(-p.Drag * dt);
                p.Vx *= k;
                p.Vy *= k;
                if (p.Kind is ParticleKind.Smoke or ParticleKind.Dust)
                    p.Vz *= k;
            }

            p.Vz -= p.Gravity * dt;
            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
            p.Z += p.Vz * dt;
            p.Spin += dt;

            if (p.Kind == ParticleKind.Smoke)
                p.Size += dt * 5f;
            else if (p.Kind == ParticleKind.Dust)
                p.Size += dt * 3f;

            if (p.Z > 0f)
                continue;

            p.Z = 0f;
            if (!HitGround(ref p))
                RemoveAt(i);
        }
    }

    /// <summary>Returns false when the particle should disappear on touchdown.</summary>
    private bool HitGround(ref Particle p)
    {
        switch (p.Kind)
        {
            case ParticleKind.Blood:
                Landed?.Invoke(p);
                return false;
            case ParticleKind.Gore:
                if (p.Bounces == 0)
                    Landed?.Invoke(p);
                if (p.Bounces < 1 && p.Vz < -28f)
                {
                    p.Bounces++;
                    p.Vz = -p.Vz * 0.32f;
                    p.Vx *= 0.45f;
                    p.Vy *= 0.45f;
                    return true;
                }

                p.Resting = true;
                p.Vx = p.Vy = p.Vz = 0f;
                return true;
            case ParticleKind.Spark:
                if (p.Bounces > 0 || p.Vz > -30f)
                    return false;
                p.Bounces++;
                p.Vz = -p.Vz * 0.3f;
                p.Vx *= 0.5f;
                p.Vy *= 0.5f;
                return true;
            case ParticleKind.Casing:
            case ParticleKind.Shell:
            case ParticleKind.Debris:
                if (p.Bounces == 0 && p.Kind != ParticleKind.Debris)
                    Landed?.Invoke(p);
                var maxBounces = p.Kind == ParticleKind.Debris ? 1 : 2;
                if (p.Bounces < maxBounces && p.Vz < -25f)
                {
                    p.Bounces++;
                    p.Vz = -p.Vz * 0.4f;
                    p.Vx *= 0.55f;
                    p.Vy *= 0.55f;
                    return true;
                }

                p.Resting = true;
                p.Vx = p.Vy = p.Vz = 0f;
                return true;
            default:
                // Smoke and dust hug the ground.
                p.Vz = 0f;
                return true;
        }
    }

    private void RemoveAt(int i)
    {
        _count--;
        _items[i] = _items[_count];
    }
}
