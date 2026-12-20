namespace OpenSandbox2D.Arena;

/// <summary>
/// The storm and its closing safe circle (pure). Each phase first waits with the next circle shown, then the
/// safe circle slides and shrinks onto it. Outside the circle, the storm hurts once a second, straight to health.
/// World pixels throughout; the circle is a true circle on the ground plane.
/// </summary>
public sealed class RoyaleStorm
{
    private readonly IReadOnlyList<RoyaleStormPhase> _phases;
    private readonly float _timeScale;
    private readonly float _worldW;
    private readonly float _worldH;
    private readonly Random _rng;
    private readonly Func<float, float, bool>? _goodCenter;
    private float _fromX, _fromY, _fromR;

    public float CenterX { get; private set; }
    public float CenterY { get; private set; }
    public float Radius { get; private set; }
    public float NextX { get; private set; }
    public float NextY { get; private set; }
    public float NextRadius { get; private set; }

    /// <summary>Phase index (0-based). Equal to <see cref="PhaseCount"/> once the last circle has closed.</summary>
    public int Phase { get; private set; }
    public bool Shrinking { get; private set; }
    /// <summary>Seconds left in the current wait or shrink.</summary>
    public float Timer { get; private set; }
    public int PhaseCount => _phases.Count;
    public bool Closed => Phase >= _phases.Count;
    public int OuterDamage { get; }

    /// <summary>Raised when a wait starts (a new circle appears) or a shrink starts.</summary>
    public event Action<RoyaleStorm>? WaitStarted;
    public event Action<RoyaleStorm>? ShrinkStarted;

    public RoyaleStorm(
        IReadOnlyList<RoyaleStormPhase> phases,
        float worldWidth,
        float worldHeight,
        int seed,
        float timeScale = 1f,
        int outerDamage = 1,
        Func<float, float, bool>? goodCenter = null)
    {
        _phases = phases;
        _worldW = MathF.Max(16f, worldWidth);
        _worldH = MathF.Max(16f, worldHeight);
        _timeScale = Math.Clamp(timeScale, 0.25f, 4f);
        _rng = new Random(seed);
        _goodCenter = goodCenter;
        OuterDamage = Math.Max(1, outerDamage);

        CenterX = _worldW * 0.5f;
        CenterY = _worldH * 0.5f;
        // The opening circle covers the whole map, corners included.
        Radius = MathF.Sqrt(_worldW * _worldW + _worldH * _worldH) * 0.5f + 32f;
        Phase = 0;
        BeginWait();
    }

    public float MaxDimension => MathF.Max(_worldW, _worldH);

    /// <summary>Health lost per second outside the circle right now.</summary>
    public int DamagePerSecond =>
        _phases.Count == 0 ? OuterDamage
        : Phase == 0 && !Shrinking ? OuterDamage
        : _phases[Math.Min(Phase, _phases.Count - 1)].DamagePerSecond;

    public bool IsOutside(float x, float y) => DistanceOutside(x, y) > 0f;

    /// <summary>How far outside the safe circle a point is (0 inside).</summary>
    public float DistanceOutside(float x, float y)
    {
        float dx = x - CenterX, dy = y - CenterY;
        return MathF.Max(0f, MathF.Sqrt(dx * dx + dy * dy) - Radius);
    }

    /// <summary>How far a point is from the edge of the next circle (0 inside it).</summary>
    public float DistanceOutsideNext(float x, float y)
    {
        float dx = x - NextX, dy = y - NextY;
        return MathF.Max(0f, MathF.Sqrt(dx * dx + dy * dy) - NextRadius);
    }

    public void Step(float dt)
    {
        if (Closed || dt <= 0f)
            return;
        Timer -= dt;
        if (Shrinking)
        {
            var p = _phases[Phase];
            float total = MathF.Max(0.01f, p.ShrinkSeconds * _timeScale);
            float t = Math.Clamp(1f - MathF.Max(0f, Timer) / total, 0f, 1f);
            CenterX = _fromX + (NextX - _fromX) * t;
            CenterY = _fromY + (NextY - _fromY) * t;
            Radius = _fromR + (NextRadius - _fromR) * t;
            if (Timer <= 0f)
            {
                CenterX = NextX;
                CenterY = NextY;
                Radius = NextRadius;
                Shrinking = false;
                Phase++;
                if (!Closed)
                    BeginWait();
                else
                    Timer = 0f;
            }
        }
        else if (Timer <= 0f)
        {
            Shrinking = true;
            _fromX = CenterX;
            _fromY = CenterY;
            _fromR = Radius;
            Timer = MathF.Max(0.01f, _phases[Phase].ShrinkSeconds * _timeScale);
            ShrinkStarted?.Invoke(this);
        }
    }

    /// <summary>LAN guest: take the host's storm as it is.</summary>
    public void ApplySnapshot(int phase, bool shrinking, float timer,
        float cx, float cy, float r, float nx, float ny, float nr)
    {
        bool newCircle = phase != Phase || (shrinking && !Shrinking);
        Phase = Math.Clamp(phase, 0, _phases.Count);
        Shrinking = shrinking;
        Timer = timer;
        CenterX = cx;
        CenterY = cy;
        Radius = r;
        NextX = nx;
        NextY = ny;
        NextRadius = nr;
        _fromX = cx;
        _fromY = cy;
        _fromR = r;
        if (newCircle)
        {
            if (shrinking) ShrinkStarted?.Invoke(this);
            else WaitStarted?.Invoke(this);
        }
    }

    private void BeginWait()
    {
        var p = _phases[Phase];
        Shrinking = false;
        Timer = p.WaitSeconds * _timeScale;
        NextRadius = MathF.Max(0f, p.RadiusFraction * MaxDimension);
        (NextX, NextY) = PickNextCenter(NextRadius);
        WaitStarted?.Invoke(this);
    }

    /// <summary>A centre whose circle sits fully inside the current one, inside the map where it can, on good ground if offered.</summary>
    private (float X, float Y) PickNextCenter(float nextR)
    {
        float slack = MathF.Max(0f, Radius - nextR);
        float bestX = CenterX, bestY = CenterY;
        for (int attempt = 0; attempt < 32; attempt++)
        {
            float a = (float)(_rng.NextDouble() * Math.PI * 2.0);
            float d = MathF.Sqrt((float)_rng.NextDouble()) * slack;
            float x = CenterX + MathF.Cos(a) * d;
            float y = CenterY + MathF.Sin(a) * d;
            float marginX = MathF.Min(nextR, _worldW * 0.5f);
            float marginY = MathF.Min(nextR, _worldH * 0.5f);
            x = Math.Clamp(x, marginX, _worldW - marginX);
            y = Math.Clamp(y, marginY, _worldH - marginY);
            // Clamping can push it past the slack; pull it back inside the current circle.
            float ox = x - CenterX, oy = y - CenterY;
            float od = MathF.Sqrt(ox * ox + oy * oy);
            if (od > slack && od > 0.001f)
            {
                x = CenterX + ox / od * slack;
                y = CenterY + oy / od * slack;
            }
            bestX = x;
            bestY = y;
            if (_goodCenter is null || _goodCenter(x, y))
                break;
        }
        return (bestX, bestY);
    }
}
