namespace OpenSandbox2D.Aquarium;

/// <summary>What the octopus is up to.</summary>
public enum OctopusMood
{
    /// <summary>Tucked into the mouth of her den, pale and mottled, breathing.</summary>
    Den,
    /// <summary>Walking along the sand on her arms.</summary>
    Crawl,
    /// <summary>At the jar, two arms reaching inside.</summary>
    Explore,
    /// <summary>Jetting through open water, arms trailing.</summary>
    Jet
}

/// <summary>A drifting puff of ink (or a rising bubble): tank pixels, age in seconds.</summary>
public sealed class Puff
{
    public float X;
    public float Y;
    public float Vx;
    public float Vy;
    public float Radius;
    public float Age;
    public float Life;
    public float Alpha => Life <= 0f ? 0f : Math.Clamp(1f - Age / Life, 0f, 1f);
}

/// <summary>
/// A single octopus in a small tank. Pure and seeded. The mantle position, pose and colour
/// flush drive the mantle sprite; eight arms are chains of points the painter draws as tapered
/// discs. Arms that reach the sand splay along it.
/// </summary>
public sealed class OctopusSim
{
    public const int Arms = 8;
    public const int Segments = 14;
    private const float ArmLength = 52f;
    private const float CrawlSpeed = 13f;
    private const float JetSpeed = 95f;

    private readonly Random _rng;
    private readonly float[,] _ax = new float[Arms, Segments + 1];
    private readonly float[,] _ay = new float[Arms, Segments + 1];
    private readonly float[] _armPhase = new float[Arms];
    private readonly List<Puff> _ink = new();
    private readonly List<Puff> _bubbles = new();
    private float _moodTime;
    private float _targetX;
    private float _time;
    private float _blinkTimer;
    private float _breathTimer;
    private bool _toJar;
    private bool _firstOuting = true;

    public OctopusSim(float width, float height, float floorY, float denX, float jarX, int seed)
    {
        Width = width;
        Height = height;
        FloorY = floorY;
        DenX = denX;
        JarX = jarX;
        _rng = new Random(seed);
        for (var i = 0; i < Arms; i++)
            _armPhase[i] = (float)(_rng.NextDouble() * Math.PI * 2);
        X = denX;
        Y = RestY;
        Facing = -1;
        Mood = OctopusMood.Den;
        _moodTime = 4f + (float)_rng.NextDouble() * 3f;
        _blinkTimer = 2f;
        _breathTimer = 1.5f;
        Flush = 0.2f;
        SolveArms(0f);
    }

    public float Width { get; }
    public float Height { get; }
    public float FloorY { get; }
    public float DenX { get; }
    public float JarX { get; }

    /// <summary>Centre of the mantle sprite.</summary>
    public float X { get; private set; }
    public float Y { get; private set; }
    public int Facing { get; private set; }
    public OctopusMood Mood { get; private set; }
    /// <summary>0 pale camouflage .. 1 deep red.</summary>
    public float Flush { get; private set; }
    /// <summary>0 upright (sitting, walking) .. 1 streamlined (jetting).</summary>
    public float Pose { get; private set; }
    /// <summary>Mantle swell from breathing, -1..1.</summary>
    public float Breath { get; private set; }
    /// <summary>True while the eyes are shut.</summary>
    public bool Blinking => _blinkTimer < 0.14f;
    /// <summary>Where the eyes look, as a unit-ish direction.</summary>
    public float GazeX { get; private set; }
    public float GazeY { get; private set; }

    public IReadOnlyList<Puff> Ink => _ink;
    public IReadOnlyList<Puff> Bubbles => _bubbles;

    /// <summary>Resting height: the mantle sits just above the sand.</summary>
    public float RestY => FloorY - 24f;

    public float ArmX(int arm, int seg) => _ax[arm, seg];
    public float ArmY(int arm, int seg) => _ay[arm, seg];

    /// <summary>Arm radius at segment <paramref name="seg"/> (thick at the crown, fine at the tip).</summary>
    public static float ArmRadius(int seg) => 0.6f + 2.8f * MathF.Pow(1f - seg / (float)Segments, 0.9f);

    public bool Contains(float x, float y) =>
        MathF.Abs(x - X) < 22f && y > Y - 18f && y < FloorY + 2f;

    public void LookAt(float x, float y)
    {
        var dx = x - X;
        var dy = y - Y;
        var d = MathF.Sqrt(dx * dx + dy * dy);
        if (d < 1f)
            return;
        GazeX = dx / d;
        GazeY = dy / d;
    }

    /// <summary>A tap on the glass. Close by: ink and jet away. Further off: she just looks.</summary>
    public void Startle(float x, float y)
    {
        LookAt(x, y);
        var dx = X - x;
        var near = MathF.Abs(dx) < 110f && MathF.Abs(Y - y) < 90f;
        if (!near)
        {
            Flush = MathF.Min(1f, Flush + 0.3f);
            return;
        }

        Flush = 1f;
        for (var i = 0; i < 14; i++)
        {
            var a = (float)(_rng.NextDouble() * Math.PI * 2);
            var sp = 10f + (float)_rng.NextDouble() * 26f;
            _ink.Add(new Puff
            {
                X = X + Facing * -10f, Y = Y + 6f,
                Vx = MathF.Cos(a) * sp - Facing * 18f, Vy = MathF.Sin(a) * sp * 0.6f,
                Radius = 3f + (float)_rng.NextDouble() * 3f,
                Life = 3.5f + (float)_rng.NextDouble() * 1.5f
            });
        }

        var away = dx >= 0 ? 1 : -1;
        var dest = away > 0 ? Width - 40f : 40f;
        StartJet(dest);
    }

    public void Update(float dt)
    {
        if (dt <= 0f)
            return;
        dt = MathF.Min(dt, 0.1f);
        _time += dt;
        _moodTime -= dt;

        switch (Mood)
        {
            case OctopusMood.Den:
                Pose = Approach(Pose, 0f, dt * 2f);
                Y = Approach(Y, RestY, dt * 20f);
                if (_moodTime <= 0f)
                {
                    // usually off to poke at the jar; sometimes just a stroll along the sand
                    _toJar = _firstOuting || _rng.NextDouble() < 0.6;
                    _firstOuting = false;
                    _targetX = _toJar ? JarX + 28f : RandRange(Width * 0.3f, Width * 0.85f);
                    StartCrawl();
                }

                break;
            case OctopusMood.Crawl:
                Pose = Approach(Pose, 0f, dt * 2f);
                var step = Math.Sign(_targetX - X) * CrawlSpeed * (0.6f + 0.4f * MathF.Abs(MathF.Sin(_time * 2.2f)));
                if (MathF.Abs(_targetX - X) < 3f || _moodTime <= 0f)
                {
                    if (_toJar && MathF.Abs(X - (JarX + 28f)) < 12f)
                    {
                        Mood = OctopusMood.Explore;
                        _moodTime = RandRange(6f, 9f);
                        _toJar = false;
                    }
                    else if (MathF.Abs(X - DenX) > 60f)
                    {
                        StartJet(DenX);
                    }
                    else
                    {
                        EnterDen();
                    }
                }
                else
                {
                    Facing = step >= 0 ? 1 : -1;
                    X += step * dt;
                    Y = RestY - MathF.Abs(MathF.Sin(_time * 2.2f)) * 2f;
                }

                break;
            case OctopusMood.Explore:
                Pose = Approach(Pose, 0f, dt * 2f);
                Facing = JarX < X ? -1 : 1;
                Y = Approach(Y, RestY, dt * 20f);
                if (_moodTime <= 0f)
                    StartJet(DenX);
                break;
            case OctopusMood.Jet:
                Pose = Approach(Pose, 1f, dt * 4f);
                var pulse = MathF.Pow(MathF.Max(0f, MathF.Sin(_time * 5f)), 2f);
                var dist = _targetX - X;
                var dir = dist >= 0 ? 1 : -1;
                Facing = dir;
                var v = (25f + JetSpeed * pulse) * MathF.Min(1f, MathF.Abs(dist) / 40f + 0.25f);
                X += dir * v * dt;
                // arc up off the sand, then settle down as she arrives
                var arc = MathF.Min(1f, MathF.Abs(dist) / 80f);
                Y = Approach(Y, RestY - 50f * arc, dt * 40f);
                if (MathF.Abs(dist) < 4f)
                {
                    if (MathF.Abs(X - DenX) < 20f)
                        EnterDen();
                    else
                        StartCrawl();
                }

                break;
        }

        X = Math.Clamp(X, 26f, Width - 26f);
        Y = Math.Clamp(Y, 22f, RestY);
        UpdateFlush(dt);
        UpdateBreath(dt);
        UpdatePuffs(dt);
        SolveArms(dt);
    }

    // ------------------------------------------------------------------ moods
    private void StartCrawl()
    {
        Mood = OctopusMood.Crawl;
        // long enough to walk there at the slowest gait, plus a little dawdling
        _moodTime = MathF.Abs(_targetX - X) / (CrawlSpeed * 0.6f) + 4f;
    }

    private void EnterDen()
    {
        Mood = OctopusMood.Den;
        _moodTime = RandRange(7f, 12f);
        X = Approach(X, DenX, 4f);
    }

    private void StartJet(float toX)
    {
        Mood = OctopusMood.Jet;
        _targetX = Math.Clamp(toX, 30f, Width - 30f);
        _moodTime = 10f;
    }

    private void UpdateFlush(float dt)
    {
        var target = Mood switch
        {
            OctopusMood.Den => 0.12f,
            OctopusMood.Crawl => 0.55f,
            OctopusMood.Explore => 0.78f + 0.18f * MathF.Sin(_time * 3.1f),
            _ => 1f
        };
        Flush = Math.Clamp(Approach(Flush, target, dt * 0.9f), 0f, 1f);
    }

    private void UpdateBreath(float dt)
    {
        Breath = MathF.Sin(_time * 1.7f);
        _breathTimer -= dt;
        if (_breathTimer <= 0f && Mood != OctopusMood.Jet)
        {
            _breathTimer = RandRange(2.5f, 4.5f);
            _bubbles.Add(new Puff
            {
                X = X - Facing * 14f, Y = Y + 4f, Vx = (float)(_rng.NextDouble() - 0.5) * 4f, Vy = -18f,
                Radius = 1f + (float)_rng.NextDouble(), Life = 6f
            });
        }

        _blinkTimer -= dt;
        if (_blinkTimer <= 0f)
            _blinkTimer = RandRange(2.5f, 6f);
    }

    private void UpdatePuffs(float dt)
    {
        for (var i = _ink.Count - 1; i >= 0; i--)
        {
            var p = _ink[i];
            p.Age += dt;
            var drag = MathF.Exp(-1.4f * dt);
            p.Vx *= drag;
            p.Vy = p.Vy * drag - 2f * dt;
            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
            p.Radius += 4.5f * dt;
            if (p.Age >= p.Life)
                _ink.RemoveAt(i);
        }

        for (var i = _bubbles.Count - 1; i >= 0; i--)
        {
            var b = _bubbles[i];
            b.Age += dt;
            b.X += (b.Vx + MathF.Sin(b.Age * 4f + i) * 3f) * dt;
            b.Y += b.Vy * dt;
            if (b.Y < 2f || b.Age >= b.Life)
                _bubbles.RemoveAt(i);
        }
    }

    // ------------------------------------------------------------------ arms
    private void SolveArms(float dt)
    {
        var seg = ArmLength / Segments;
        for (var i = 0; i < Arms; i++)
        {
            var side = i - (Arms - 1) / 2f;              // -3.5 .. 3.5
            float rootX, rootY, angle, curlAmp, curlBias;
            var wave = _time * (Mood == OctopusMood.Jet ? 6f : Mood == OctopusMood.Crawl ? 2.4f : 0.9f) + _armPhase[i];

            if (Pose > 0.5f)
            {
                // streamlined: arms stream out behind the mantle
                rootX = X - Facing * 12f + side * 0.4f;
                rootY = Y + 2f + side * 1.1f;
                angle = (Facing > 0 ? MathF.PI : 0f) - Facing * side * 0.05f;
                curlAmp = 0.25f;
                curlBias = side * 0.04f;
            }
            else
            {
                rootX = X + side * 2.6f;
                rootY = Y + 9f;
                angle = MathF.PI / 2f - side * 0.3f;     // fan out sideways and down
                curlAmp = Mood == OctopusMood.Den ? 0.35f : 0.7f;
                curlBias = -MathF.Sign(side) * 1.4f;      // tips curl outward
                if (Mood == OctopusMood.Crawl)
                    angle -= Facing * 0.25f;
            }

            _ax[i, 0] = rootX;
            _ay[i, 0] = rootY;
            var reach = Mood == OctopusMood.Explore && (i == (Facing < 0 ? 0 : Arms - 1) || i == (Facing < 0 ? 1 : Arms - 2));
            for (var k = 1; k <= Segments; k++)
            {
                var t = k / (float)Segments;
                var a = angle + curlBias * t * t + curlAmp * MathF.Sin(wave - k * 0.45f) * t;
                if (reach)
                {
                    // point at the jar mouth, with a little searching wriggle
                    var tx = JarX;
                    var ty = FloorY - 16f;
                    a = MathF.Atan2(ty - _ay[i, k - 1], tx - _ax[i, k - 1]) + 0.25f * MathF.Sin(wave * 2f - k * 0.6f) * t;
                }

                var nx = _ax[i, k - 1] + MathF.Cos(a) * seg;
                var ny = _ay[i, k - 1] + MathF.Sin(a) * seg;
                if (ny > FloorY)
                {
                    // on the sand: slide along it in the direction the arm was heading
                    var run = MathF.Sign(MathF.Cos(a));
                    if (run == 0)
                        run = side < 0 ? -1 : 1;
                    var drop = FloorY - _ay[i, k - 1];
                    nx = _ax[i, k - 1] + run * MathF.Sqrt(MathF.Max(0f, seg * seg - drop * drop));
                    ny = FloorY;
                }

                _ax[i, k] = Math.Clamp(nx, 1f, Width - 1f);
                _ay[i, k] = Math.Clamp(ny, 1f, FloorY);
            }
        }
    }

    private float RandRange(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

    private static float Approach(float v, float target, float step) =>
        v < target ? MathF.Min(target, v + step) : MathF.Max(target, v - step);
}
