namespace OpenSandbox2D.Weather;

public enum WeatherEventKind : byte
{
    /// <summary>A strike: the flash starts now.</summary>
    Lightning,
    /// <summary>The strike's thunder arrives (later the farther away it was).</summary>
    Thunder
}

/// <summary>
/// One weather event for audio and effects.
/// <paramref name="Distance"/> 0 = overhead .. 1 = far off; <paramref name="Strength"/> 0..1;
/// <paramref name="Seed"/> picks the bolt shape and spot so every machine draws the same bolt.
/// </summary>
public readonly record struct WeatherEvent(WeatherEventKind Kind, float Distance, float Strength, int Seed);

/// <summary>
/// Lightning strikes as a Poisson process, a flickering flash envelope, and thunder delayed by distance
/// (sound covers a kilometre in about three seconds). Pure, real seconds.
/// </summary>
public sealed class Lightning
{
    /// <summary>Seconds from the flash to the thunder at distance 1.</summary>
    public const float MaxThunderDelay = 6f;

    // A real flash is several return strokes: bright, a dip, a second stroke, then a weaker third.
    private static readonly (float At, float Peak, float Decay)[] Strokes =
    {
        (0f, 1f, 22f),
        (0.085f, 0.8f, 18f),
        (0.21f, 0.45f, 12f)
    };

    private readonly List<(float Delay, WeatherEvent Event)> _pendingThunder = new();
    private WeatherRng _rng;
    private float _sinceStrike = 99f;
    private float _strikeBrightness;

    public Lightning(int seed) => _rng = new WeatherRng(seed ^ 0x2545f491);

    /// <summary>Counts strikes, so a LAN guest can tell a new one from a repeat snapshot.</summary>
    public int Serial { get; private set; }
    public float LastDistance { get; private set; } = 1f;
    public int LastSeed { get; private set; }

    public float Flash => Envelope(_sinceStrike) * _strikeBrightness;

    public static float Envelope(float t)
    {
        if (t < 0f)
            return 0f;
        var v = 0f;
        foreach (var (at, peak, decay) in Strokes)
        {
            if (t >= at)
                v = MathF.Max(v, peak * MathF.Exp(-(t - at) * decay));
        }

        return v < 0.004f ? 0f : v;
    }

    /// <summary>Advance; maybe strike. <paramref name="strikesPerMinute"/> is already scaled by storm strength.</summary>
    public void Update(float dt, float strikesPerMinute, List<WeatherEvent> events)
    {
        if (dt <= 0f)
            return;
        _sinceStrike += dt;

        for (var i = _pendingThunder.Count - 1; i >= 0; i--)
        {
            var (delay, ev) = _pendingThunder[i];
            delay -= dt;
            if (delay <= 0f)
            {
                events.Add(ev);
                _pendingThunder.RemoveAt(i);
            }
            else
                _pendingThunder[i] = (delay, ev);
        }

        if (strikesPerMinute <= 0f)
            return;
        // Never two flashes on top of each other.
        if (_sinceStrike < 1.2f)
            return;
        var p = 1f - MathF.Exp(-strikesPerMinute / 60f * dt);
        if (_rng.NextFloat() < p)
            Strike(_rng.NextFloat(), events);
    }

    /// <summary>Force a strike (console, harness, or a LAN guest replaying the host's).</summary>
    public void Strike(float distance, List<WeatherEvent> events, int? seed = null)
    {
        distance = Math.Clamp(distance, 0f, 1f);
        var s = seed ?? (int)(_rng.NextUInt() & 0x7fffffff);
        Serial++;
        LastDistance = distance;
        LastSeed = s;
        _sinceStrike = 0f;
        _strikeBrightness = 1f - 0.65f * distance;
        events.Add(new WeatherEvent(WeatherEventKind.Lightning, distance, _strikeBrightness, s));
        var loud = 1f - 0.7f * distance;
        _pendingThunder.Add((ThunderDelay(distance), new WeatherEvent(WeatherEventKind.Thunder, distance, loud, s)));
    }

    public static float ThunderDelay(float distance) => 0.25f + Math.Clamp(distance, 0f, 1f) * (MaxThunderDelay - 0.25f);

    /// <summary>Sync from a host snapshot: a new serial means a strike this machine has not seen.</summary>
    public void ApplyRemote(int serial, float distance, int seed, List<WeatherEvent> events)
    {
        if (serial == Serial)
            return;
        Strike(distance, events, seed);
        Serial = serial;
    }
}
