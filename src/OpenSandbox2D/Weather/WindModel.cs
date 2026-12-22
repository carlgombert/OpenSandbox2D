namespace OpenSandbox2D.Weather;

/// <summary>
/// Base wind plus gusts in real seconds. A gust rises fast, holds, then dies away; calm gaps between gusts shrink
/// as gustiness rises. Direction wanders slowly around the prevailing heading. Pure and seeded.
/// </summary>
public sealed class WindModel
{
    private const float Rise = 0.7f;
    private const float Fall = 2.2f;

    private WeatherRng _rng;
    private float _gapLeft;
    private float _gustAge = -1f;
    private float _gustHold;
    private float _gustPeak;
    private float _heading;
    private float _headingTarget;
    private float _headingTimer;

    public WindModel(int seed)
    {
        _rng = new WeatherRng(seed ^ 0x5bd1e995);
        _gapLeft = _rng.Range(2f, 6f);
        Prevailing = 0.25f;
        _heading = Prevailing;
        _headingTarget = Prevailing;
    }

    /// <summary>Prevailing heading in radians (0 = blowing east, positive tilts south).</summary>
    public float Prevailing { get; set; }

    public float Gust { get; private set; }
    public float Heading => _heading;

    public void Update(float dt, float gustiness)
    {
        if (dt <= 0f)
            return;
        gustiness = Math.Clamp(gustiness, 0f, 1f);

        if (_gustAge >= 0f)
        {
            _gustAge += dt;
            var t = _gustAge;
            if (t < Rise)
                Gust = _gustPeak * Smooth(t / Rise);
            else if (t < Rise + _gustHold)
                Gust = _gustPeak;
            else if (t < Rise + _gustHold + Fall)
                Gust = _gustPeak * (1f - Smooth((t - Rise - _gustHold) / Fall));
            else
            {
                Gust = 0f;
                _gustAge = -1f;
                _gapLeft = NextGap(gustiness);
            }
        }
        else
        {
            Gust = 0f;
            _gapLeft -= dt;
            if (_gapLeft <= 0f && gustiness > 0.02f)
            {
                _gustAge = 0f;
                _gustHold = _rng.Range(0.3f, 1.6f);
                _gustPeak = gustiness * _rng.Range(0.45f, 1f);
            }
            else if (_gapLeft <= 0f)
                _gapLeft = NextGap(gustiness);
        }

        _headingTimer -= dt;
        if (_headingTimer <= 0f)
        {
            _headingTimer = _rng.Range(6f, 14f);
            _headingTarget = Prevailing + _rng.Range(-0.35f, 0.35f);
        }

        var k = 1f - MathF.Exp(-dt * 0.35f);
        _heading += (_headingTarget - _heading) * k;
    }

    /// <summary>Wind vector for a base speed: gusts add up to +60% speed.</summary>
    public (float X, float Y) Vector(float baseSpeed)
    {
        var speed = Math.Max(0f, baseSpeed) * (1f + 0.6f * Gust) + 0.25f * Gust * Math.Max(0f, baseSpeed);
        // Y is foreshortened: wind across the screen reads stronger than wind toward the viewer.
        return (MathF.Cos(_heading) * speed, MathF.Sin(_heading) * speed * 0.5f);
    }

    private float NextGap(float gustiness) =>
        _rng.Range(1.5f, 4f) + (1f - gustiness) * _rng.Range(4f, 12f);

    private static float Smooth(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - 2f * x);
    }
}
