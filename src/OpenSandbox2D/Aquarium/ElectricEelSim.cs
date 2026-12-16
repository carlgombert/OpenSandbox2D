namespace OpenSandbox2D.Aquarium;

/// <summary>What the electric eel is up to.</summary>
public enum ElectricEelMood
{
    /// <summary>Gliding slowly round the tank, sensing with weak pulses.</summary>
    Cruise,
    /// <summary>Heading up for air: electric eels have to breathe at the surface.</summary>
    Rise,
    /// <summary>Gulping air at the surface.</summary>
    Gulp,
    /// <summary>Back down after a breath.</summary>
    Dive
}

/// <summary>
/// The electric eel. The head steers toward wander targets with a limited turn rate and the
/// body follows it like a rope, segment by segment, so it bends round smooth curves the way a
/// real eel does (it swims by rippling its long under-fin, not by wriggling). It surfaces to
/// breathe every so often, hunts with a lunge and a volley now and then, and answers a tap
/// near it with a full defensive discharge. <see cref="Volts"/> is what a meter in the tank
/// would read: a flicker of a few volts from its sensing pulses, spiking on a discharge.
/// Pure and seeded.
/// </summary>
public sealed class ElectricEelSim
{
    public const int Segments = 30;
    public const float SegmentLength = 4.6f;
    private const float CruiseSpeed = 15f;
    private const float TurnRate = 1.3f;
    private const float ZapSeconds = 0.75f;
    private const float Margin = 14f;

    private readonly float[] _x = new float[Segments];
    private readonly float[] _y = new float[Segments];
    private readonly List<Puff> _bubbles = new();
    private readonly Random _rng;
    private float _heading;
    private float _speed = CruiseSpeed;
    private float _targetX;
    private float _targetY;
    private float _moodTime;
    private float _breathIn;
    private float _huntIn;
    private float _zapTime;
    private float _zapPeak;
    private float _sense;
    private float _time;

    public ElectricEelSim(float width, float height, float floorY, float maxVolts, int seed)
    {
        Width = width;
        Height = height;
        FloorY = floorY;
        MaxVolts = maxVolts;
        _rng = new Random(seed);
        _heading = _rng.NextDouble() < 0.5 ? 0f : MathF.PI;
        var hx = width * RandRange(0.35f, 0.65f);
        var hy = floorY * RandRange(0.5f, 0.75f);
        for (var i = 0; i < Segments; i++)
        {
            _x[i] = hx - MathF.Cos(_heading) * SegmentLength * i;
            _y[i] = hy;
        }

        ClampBody();
        Mood = ElectricEelMood.Cruise;
        _breathIn = RandRange(14f, 24f);
        _huntIn = RandRange(9f, 16f);
        PickTarget();
    }

    public float Width { get; }
    public float Height { get; }
    /// <summary>Top of the riverbed.</summary>
    public float FloorY { get; }
    public float MaxVolts { get; }
    public ElectricEelMood Mood { get; private set; }
    /// <summary>Meter reading in volts.</summary>
    public float Volts { get; private set; }
    /// <summary>Highest reading of the current discharge, for the meter's peak hold.</summary>
    public float PeakVolts { get; private set; }
    /// <summary>1 at the start of a discharge, fading to 0.</summary>
    public float Zap => _zapTime <= 0f ? 0f : _zapTime / ZapSeconds;
    public bool Zapping => _zapTime > 0f;
    public float Time => _time;
    public float HeadX => _x[0];
    public float HeadY => _y[0];
    /// <summary>Which way the head points, radians (0 = right).</summary>
    public float Heading => _heading;
    public IReadOnlyList<Puff> Bubbles => _bubbles;

    /// <summary>Body point <paramref name="i"/>: 0 is the head, <see cref="Segments"/> - 1 the tail tip.</summary>
    public float BodyX(int i) => _x[i];
    public float BodyY(int i) => _y[i];

    public bool Contains(float x, float y, float pad = 5f)
    {
        for (var i = 0; i < Segments; i += 2)
        {
            if (MathF.Abs(_x[i] - x) <= pad && MathF.Abs(_y[i] - y) <= pad)
                return true;
        }

        return false;
    }

    /// <summary>Shortest distance from (x, y) to the eel's body.</summary>
    public float DistanceTo(float x, float y)
    {
        var best = float.MaxValue;
        for (var i = 0; i < Segments; i++)
        {
            var dx = _x[i] - x;
            var dy = _y[i] - y;
            best = MathF.Min(best, dx * dx + dy * dy);
        }

        return MathF.Sqrt(best);
    }

    /// <summary>A tap on the glass. Close to the eel: a full defensive discharge. Further off it just turns.</summary>
    public void Startle(float x, float y)
    {
        if (DistanceTo(x, y) < 70f)
        {
            Discharge(RandRange(0.86f, 1f));
            // and away from whatever that was
            _targetX = Math.Clamp(_x[0] + (_x[0] - x) * 2f, Margin, Width - Margin);
            _targetY = Math.Clamp(_y[0] + (_y[0] - y), Margin, FloorY - Margin);
            if (Mood == ElectricEelMood.Gulp)
                Mood = ElectricEelMood.Dive;
            return;
        }

        _targetX = Math.Clamp(x, Margin, Width - Margin);
        _targetY = Math.Clamp(y, Margin, FloorY - Margin);
    }

    public void Discharge(float strength)
    {
        _zapTime = ZapSeconds;
        _zapPeak = MaxVolts * Math.Clamp(strength, 0f, 1f);
        PeakVolts = _zapPeak;
    }

    public void Update(float dt)
    {
        if (dt <= 0f)
            return;
        dt = MathF.Min(dt, 0.1f);
        _time += dt;
        _moodTime -= dt;
        _breathIn -= dt;
        _huntIn -= dt;

        Steer(dt);
        Swim(dt);
        UpdateMeter(dt);
        UpdateBubbles(dt);
    }

    private void Steer(float dt)
    {
        switch (Mood)
        {
            case ElectricEelMood.Cruise:
                _speed = Approach(_speed, CruiseSpeed, 20f * dt);
                if (Near(_targetX, _targetY, 16f) || _moodTime <= 0f)
                    PickTarget();
                if (_breathIn <= 0f)
                {
                    Mood = ElectricEelMood.Rise;
                    _targetX = Math.Clamp(_x[0] + MathF.Cos(_heading) * 50f, Margin * 2f, Width - Margin * 2f);
                    _targetY = 3f;
                    _moodTime = 20f;
                }
                else if (_huntIn <= 0f)
                {
                    // a lunge at something only it can sense, and a hunting volley
                    _huntIn = RandRange(14f, 24f);
                    _speed = CruiseSpeed * 3.2f;
                    Discharge(RandRange(0.45f, 0.7f));
                }

                break;
            case ElectricEelMood.Rise:
                _speed = Approach(_speed, CruiseSpeed * 1.4f, 20f * dt);
                if (_y[0] <= 6f || _moodTime <= 0f)
                {
                    Mood = ElectricEelMood.Gulp;
                    _moodTime = 1.1f;
                    for (var i = 0; i < 9; i++)
                    {
                        _bubbles.Add(new Puff
                        {
                            X = _x[0] + RandRange(-3f, 3f), Y = _y[0] + RandRange(0f, 6f),
                            Vx = RandRange(-6f, 6f), Vy = RandRange(-30f, -14f),
                            Radius = RandRange(1f, 2.5f), Life = 1.2f
                        });
                    }
                }

                break;
            case ElectricEelMood.Gulp:
                _speed = Approach(_speed, 3f, 30f * dt);
                if (_moodTime <= 0f)
                {
                    Mood = ElectricEelMood.Dive;
                    _targetX = Math.Clamp(_x[0] + RandRange(-90f, 90f), Margin, Width - Margin);
                    _targetY = FloorY * RandRange(0.6f, 0.85f);
                    _moodTime = 12f;
                    _breathIn = RandRange(30f, 48f);
                }

                break;
            case ElectricEelMood.Dive:
                _speed = Approach(_speed, CruiseSpeed * 1.2f, 20f * dt);
                if (Near(_targetX, _targetY, 18f) || _moodTime <= 0f)
                {
                    Mood = ElectricEelMood.Cruise;
                    PickTarget();
                }

                break;
        }

        // turn the head toward the target, but never faster than a long body can bend
        var want = MathF.Atan2(_targetY - _y[0], _targetX - _x[0]);
        var diff = Wrap(want - _heading);
        var maxTurn = TurnRate * dt * (Mood == ElectricEelMood.Gulp ? 0.3f : 1f);
        _heading = Wrap(_heading + Math.Clamp(diff, -maxTurn, maxTurn));
    }

    private void Swim(float dt)
    {
        _x[0] += MathF.Cos(_heading) * _speed * dt;
        _y[0] += MathF.Sin(_heading) * _speed * dt;
        // the body follows the head like a rope: each point keeps one segment behind the one ahead
        for (var i = 1; i < Segments; i++)
        {
            var dx = _x[i] - _x[i - 1];
            var dy = _y[i] - _y[i - 1];
            var d = MathF.Sqrt(dx * dx + dy * dy);
            if (d < 0.0001f)
            {
                dx = -MathF.Cos(_heading);
                dy = -MathF.Sin(_heading);
                d = 1f;
            }

            _x[i] = _x[i - 1] + dx / d * SegmentLength;
            _y[i] = _y[i - 1] + dy / d * SegmentLength;
        }

        ClampBody();
    }

    /// <summary>Keeps the eel in the water and off the glass: a point that would poke through slides
    /// along the wall instead, still one segment from the point ahead of it.</summary>
    private void ClampBody()
    {
        const float minX = 3f, minY = 3f;
        var maxX = Width - 3f;
        var maxY = FloorY - 3f;
        _x[0] = Math.Clamp(_x[0], 6f, Width - 6f);
        _y[0] = Math.Clamp(_y[0], 3f, FloorY - 4f);
        for (var i = 1; i < Segments; i++)
        {
            var px = _x[i - 1];
            var py = _y[i - 1];
            var x = _x[i];
            var y = _y[i];
            if (x < minX || x > maxX)
            {
                x = Math.Clamp(x, minX, maxX);
                y = Slide(py, x - px, y);
            }

            if (y < minY || y > maxY)
            {
                y = Math.Clamp(y, minY, maxY);
                x = Slide(px, y - py, x);
            }

            _x[i] = Math.Clamp(x, minX, maxX);
            _y[i] = Math.Clamp(y, minY, maxY);
        }
    }

    /// <summary>The other coordinate of a point one segment from the previous one, given one offset.</summary>
    private static float Slide(float from, float offset, float was)
    {
        var rest = SegmentLength * SegmentLength - offset * offset;
        if (rest <= 0f)
            return from;
        var side = was >= from ? 1f : -1f;
        return from + side * MathF.Sqrt(rest);
    }

    private void UpdateMeter(float dt)
    {
        // sensing: a steady patter of weak pulses, a few volts
        _sense += dt * 9f;
        var idle = 3f + 5f * MathF.Abs(MathF.Sin(_sense)) * MathF.Abs(MathF.Sin(_sense * 0.37f + 1f));
        if (_zapTime > 0f)
        {
            _zapTime = MathF.Max(0f, _zapTime - dt);
            // a volley: several hundred pulses a second, so the meter flickers near the peak and falls away
            var k = _zapTime / ZapSeconds;
            var flicker = 0.75f + 0.25f * MathF.Abs(MathF.Sin(_time * 90f));
            Volts = MathF.Max(idle, _zapPeak * MathF.Pow(k, 0.6f) * flicker);
        }
        else
        {
            Volts = Approach(Volts, idle, 400f * dt);
            PeakVolts = MathF.Max(0f, PeakVolts - 120f * dt);
        }
    }

    private void UpdateBubbles(float dt)
    {
        for (var i = _bubbles.Count - 1; i >= 0; i--)
        {
            var b = _bubbles[i];
            b.Age += dt;
            b.X += b.Vx * dt;
            b.Y += b.Vy * dt;
            if (b.Y < 1f || b.Age >= b.Life)
                _bubbles.RemoveAt(i);
        }
    }

    private void PickTarget()
    {
        _targetX = RandRange(Margin * 2f, Width - Margin * 2f);
        _targetY = RandRange(FloorY * 0.3f, FloorY - Margin);
        _moodTime = RandRange(8f, 14f);
    }

    private bool Near(float x, float y, float r)
    {
        var dx = _x[0] - x;
        var dy = _y[0] - y;
        return dx * dx + dy * dy < r * r;
    }

    private static float Wrap(float a)
    {
        while (a > MathF.PI)
            a -= MathF.PI * 2f;
        while (a < -MathF.PI)
            a += MathF.PI * 2f;
        return a;
    }

    private static float Approach(float v, float target, float step) =>
        v < target ? MathF.Min(target, v + step) : MathF.Max(target, v - step);

    private float RandRange(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
}
