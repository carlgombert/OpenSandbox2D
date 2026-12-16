namespace OpenSandbox2D.Ui.Casino;

/// <summary>
/// Motion of one slot reel, in rows. Position is a strip index that decreases while the reel
/// spins (symbols travel downward). A spin runs at constant speed, eases to a stop exactly on
/// the target stop, overshoots slightly and settles back. Pure math so it can be paced by dt.
/// </summary>
public sealed class SlotReelSpin
{
    public const float Speed = 22f;      // rows per second at full spin
    private const float Decel = 0.32f;   // seconds spent slowing down
    private const float BounceTime = 0.2f;
    private const float BounceRows = 0.22f;

    private readonly int _length;
    private float _p0;
    private float _travel;
    private float _cruise;
    private float _t = 999f;
    private int _target;

    public SlotReelSpin(int stripLength, int stop)
    {
        _length = stripLength;
        _target = stop;
        _p0 = stop;
    }

    public int Target => _target;

    /// <summary>True from the spin start until the bounce settles.</summary>
    public bool Moving => _t < Duration;

    /// <summary>True once the reel has reached its stop (the bounce may still be playing).</summary>
    public bool Landed => _t >= _cruise + Decel;

    /// <summary>Seconds since the reel landed, or negative while it is still travelling.</summary>
    public float SinceLanded => _t - (_cruise + Decel);

    private float Duration => _cruise + Decel + BounceTime;

    /// <summary>Current speed in rows per second (for motion blur).</summary>
    public float Velocity
    {
        get
        {
            if (_t < _cruise)
                return Speed;
            var u = (_t - _cruise) / Decel;
            return u < 1f ? Speed * (1f - u) : 0f;
        }
    }

    /// <summary>Strip position in rows (fractional while moving). Wraps freely; callers take it modulo the strip.</summary>
    public float Position
    {
        get
        {
            if (_t <= 0f)
                return _p0;
            if (_t < _cruise)
                return _p0 - Speed * _t;
            var td = _t - _cruise;
            if (td < Decel)
                return _p0 - Speed * _cruise - Speed * (td - td * td / (2f * Decel));
            var landed = _p0 - _travel;
            var tb = td - Decel;
            if (tb >= BounceTime)
                return landed;
            // Overshoot past the stop, then spring back.
            var k = tb / BounceTime;
            return landed - BounceRows * MathF.Sin(MathF.PI * k) * (1f - k * 0.5f);
        }
    }

    /// <summary>Start spinning now toward <paramref name="stop"/>, landing after about <paramref name="seconds"/>.</summary>
    public void Start(int stop, float seconds)
    {
        _p0 = Wrap(Position);
        _target = stop;
        Plan(seconds);
        _t = 0f;
    }

    /// <summary>Hurry an unfinished spin so it lands after about <paramref name="seconds"/> from now.</summary>
    public void Hurry(float seconds)
    {
        if (Landed || _t < 0f)
            return;
        // Keep moving from the current spot at full speed; only shorten the remaining travel.
        _p0 = Wrap(Position);
        Plan(seconds);
        _t = 0f;
    }

    /// <summary>Jump to the end of the spin (screenshot harness, reopening the machine).</summary>
    public void Snap(int stop)
    {
        _target = stop;
        _p0 = stop;
        _travel = 0f;
        _cruise = 0f;
        _t = 999f;
    }

    /// <summary>Freeze mid-spin at a fraction of the way through the cruise (screenshot harness).</summary>
    public void SnapToCruise(float fraction) => _t = _cruise * Math.Clamp(fraction, 0f, 1f);

    public void Update(float dt) => _t += dt;

    private void Plan(float seconds)
    {
        // Distance to the target going downward, plus whole turns to fill the requested time.
        var delta = ((_p0 - _target) % _length + _length) % _length;
        var wanted = Speed * MathF.Max(0.05f, seconds - Decel) + Speed * Decel / 2f;
        var turns = MathF.Max(0f, MathF.Round((wanted - delta) / _length));
        _travel = delta + turns * _length;
        var minTravel = Speed * Decel / 2f;
        while (_travel < minTravel)
            _travel += _length;
        _cruise = (_travel - minTravel) / Speed;
    }

    private float Wrap(float p) => ((p % _length) + _length) % _length;
}
