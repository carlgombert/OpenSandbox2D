namespace OpenSandbox2D.Market;

/// <summary>
/// Deterministic 64-bit PRNG (SplitMix64) with Gaussian and Student-t draws.
/// Pure C#, serializable state so saves and tests reproduce runs identically.
/// </summary>
public sealed class MarketRng
{
    public ulong State { get; private set; }

    public MarketRng(ulong seed)
    {
        State = seed == 0 ? 0x9E3779B97F4A7C15UL : seed;
    }

    public void Restore(ulong state) =>
        State = state == 0 ? 0x9E3779B97F4A7C15UL : state;

    public ulong NextUInt64()
    {
        var z = State += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    /// <summary>Uniform double in [0, 1).</summary>
    public double NextDouble() => (NextUInt64() >> 11) * (1.0 / (1UL << 53));

    public double NextRange(double min, double max) => min + (max - min) * NextDouble();

    public int NextInt(int maxExclusive) =>
        maxExclusive <= 1 ? 0 : (int)(NextUInt64() % (ulong)maxExclusive);

    /// <summary>Standard normal N(0, 1) via Box-Muller.</summary>
    public double NextNormal()
    {
        var u1 = Math.Max(1e-12, NextDouble());
        var u2 = NextDouble();
        return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
    }

    /// <summary>Student-t draw with <paramref name="df"/> degrees of freedom (fat tails; clamped for stability).</summary>
    public double NextStudentT(int df = 3)
    {
        var z = NextNormal();
        var chi2 = 0.0;
        for (var i = 0; i < df; i++)
        {
            var g = NextNormal();
            chi2 += g * g;
        }
        var t = z / Math.Sqrt(Math.Max(1e-6, chi2 / df));
        return Math.Clamp(t, -6.0, 6.0);
    }
}
