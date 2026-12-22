namespace OpenSandbox2D.Weather;

/// <summary>Tiny seeded xorshift generator so weather is reproducible from a seed on every platform. Pure.</summary>
public struct WeatherRng
{
    private uint _state;

    public WeatherRng(int seed) => _state = (uint)seed * 2654435761u | 1u;

    public uint NextUInt()
    {
        var s = _state;
        s ^= s << 13;
        s ^= s >> 17;
        s ^= s << 5;
        _state = s;
        return s;
    }

    /// <summary>Uniform in [0, 1).</summary>
    public float NextFloat() => (NextUInt() >> 8) / 16777216f;

    public float Range(float min, float max) => min + (max - min) * NextFloat();
}
