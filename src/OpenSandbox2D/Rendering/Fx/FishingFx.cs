using OpenSandbox2D.Fishing;

namespace OpenSandbox2D.Rendering.Fx;

/// <summary>
/// Cosmetic state around a fishing session: water rings, droplets, rod spring, reel spin and the meter's
/// slide-in. World positions are ground pixels; driven by <see cref="FishingSession"/> cues.
/// </summary>
public sealed class FishingFx
{
    public readonly record struct Ring(float X, float Y, float Age, float Life, float Size);

    public struct Drop
    {
        public float X, Y, Z, Vx, Vy, Vz, Age;
    }

    private readonly List<Ring> _rings = new();
    private readonly List<Drop> _drops = new();
    private readonly Random _rng = new(5);
    private float _idleRing;

    public IReadOnlyList<Ring> Rings => _rings;
    public IReadOnlyList<Drop> Drops => _drops;
    /// <summary>Seconds since the session began; drives bobbing and bubbles.</summary>
    public float Time { get; private set; }
    /// <summary>Rod pitch in degrees (0 = level forward, 90 = straight up, &gt;90 = behind the head).</summary>
    public float RodPitch { get; private set; } = 65f;
    private float _rodVel;
    /// <summary>Reel handle angle, radians.</summary>
    public float ReelAngle { get; private set; }
    /// <summary>0..1 slide-in of the catch meter.</summary>
    public float Meter { get; private set; }
    /// <summary>Seconds since the fish last left the bar (meter shake).</summary>
    public float SinceSlip { get; private set; } = 9f;
    /// <summary>Seconds since the bite (the "!" pop).</summary>
    public float SinceBite { get; private set; } = 9f;

    public void Reset()
    {
        _rings.Clear();
        _drops.Clear();
        Time = 0f;
        RodPitch = 65f;
        _rodVel = 0f;
        Meter = 0f;
    }

    public void Update(float dt, FishingSession s, float bobberX, float bobberY)
    {
        Time += dt;
        SinceBite += dt;
        SinceSlip = s.Phase == FishingPhase.Reeling && !s.InBar ? 0f : SinceSlip + dt;

        foreach (var cue in s.Cues)
        {
            switch (cue)
            {
                case FishingCue.Splash:
                    AddRing(bobberX, bobberY, 0.9f, 1.2f);
                    AddRing(bobberX, bobberY, 0.6f, 0.6f);
                    Spray(bobberX, bobberY, 6, 40f);
                    break;
                case FishingCue.Nibble:
                    AddRing(bobberX, bobberY, 0.6f, 0.7f);
                    break;
                case FishingCue.Bite:
                    SinceBite = 0f;
                    AddRing(bobberX, bobberY, 0.8f, 1.3f);
                    Spray(bobberX, bobberY, 5, 34f);
                    break;
                case FishingCue.Caught:
                case FishingCue.Escaped:
                    Spray(bobberX, bobberY, 9, 55f);
                    AddRing(bobberX, bobberY, 1f, 1.5f);
                    break;
            }
        }

        if (s.Phase == FishingPhase.Waiting)
        {
            _idleRing -= dt;
            if (_idleRing <= 0f)
            {
                AddRing(bobberX, bobberY, 1.4f, 0.8f);
                _idleRing = 1.6f;
            }
        }
        else if (s.Phase == FishingPhase.Reeling)
        {
            _idleRing -= dt;
            if (_idleRing <= 0f)
            {
                AddRing(bobberX + (float)(_rng.NextDouble() * 6 - 3), bobberY, 0.5f, 0.55f);
                if (_rng.NextDouble() < 0.4)
                    Spray(bobberX, bobberY, 2, 26f);
                _idleRing = 0.22f;
            }
        }

        StepRod(dt, s);
        if (s.Phase == FishingPhase.Reeling)
            ReelAngle += dt * (s.InBar ? 14f : 4f);
        var meterTarget = s.Phase == FishingPhase.Reeling ? 1f : 0f;
        Meter += (meterTarget - Meter) * Math.Min(1f, dt * 14f);

        for (var i = _rings.Count - 1; i >= 0; i--)
        {
            var r = _rings[i];
            r = r with { Age = r.Age + dt };
            if (r.Age >= r.Life)
                _rings.RemoveAt(i);
            else
                _rings[i] = r;
        }

        for (var i = _drops.Count - 1; i >= 0; i--)
        {
            var d = _drops[i];
            d.Age += dt;
            d.X += d.Vx * dt;
            d.Y += d.Vy * dt;
            d.Vz -= 260f * dt;
            d.Z += d.Vz * dt;
            if (d.Z <= 0f && d.Age > 0.05f)
                _drops.RemoveAt(i);
            else
                _drops[i] = d;
        }
    }

    /// <summary>Spring the rod toward the pose the phase calls for.</summary>
    private void StepRod(float dt, FishingSession s)
    {
        var target = s.Phase switch
        {
            FishingPhase.Ready => 68f,
            FishingPhase.Charging => 75f + 55f * s.Power,
            FishingPhase.Casting => 22f,
            FishingPhase.Waiting => 34f,
            FishingPhase.Bite => 24f + MathF.Sin(Time * 40f) * 4f,
            FishingPhase.Reeling => 52f + (s.InBar ? 6f : -6f) + MathF.Sin(Time * 31f) * 3f,
            _ => s.Outcome == FishingOutcome.Caught ? 80f : 60f
        };
        var stiff = s.Phase == FishingPhase.Casting ? 420f : 160f;
        _rodVel += (target - RodPitch) * stiff * dt;
        _rodVel *= MathF.Exp(-16f * dt);
        RodPitch += _rodVel * dt;
    }

    private void AddRing(float x, float y, float life, float size) => _rings.Add(new Ring(x, y, 0f, life, size));

    private void Spray(float x, float y, int n, float speed)
    {
        for (var i = 0; i < n; i++)
        {
            var a = (float)(_rng.NextDouble() * Math.PI * 2);
            var v = speed * (0.3f + (float)_rng.NextDouble() * 0.7f);
            _drops.Add(new Drop
            {
                X = x, Y = y, Z = 1f,
                Vx = MathF.Cos(a) * v * 0.5f,
                Vy = MathF.Sin(a) * v * 0.25f,
                Vz = 50f + (float)_rng.NextDouble() * 50f
            });
        }
    }
}
