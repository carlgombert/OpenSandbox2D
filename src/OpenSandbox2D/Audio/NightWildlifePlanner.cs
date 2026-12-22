namespace OpenSandbox2D.Audio;

/// <summary>One-shot distant night wildlife call scheduled by <see cref="NightWildlifePlanner"/>.</summary>
public readonly record struct NightCall(int VariantIndex, float Volume, float Pitch, float Pan);

/// <summary>
/// Schedules sparse, organic distant night wildlife calls (such as Tawny Owl hoots) during dusk and night,
/// Stardew Valley style. Silent by day, in heavy rain, or while paused; gently muffled indoors. Pure C#.
/// </summary>
public sealed class NightWildlifePlanner
{
    private const float MinGapSeconds = 16f;
    private const float MaxGapSeconds = 36f;

    private readonly Random _rng;
    private readonly int _variants;
    private float _cooldown;
    private bool _wasNight;

    public NightWildlifePlanner(int variants = 2, Random? rng = null)
    {
        _variants = Math.Max(1, variants);
        _rng = rng ?? new Random();
        _cooldown = NextGap(initial: true);
    }

    public float CooldownRemaining => _cooldown;

    public NightCall? Update(in AmbientContext ctx, float dt)
    {
        if (dt <= 0f || ctx.Paused || ctx.InTitle || string.IsNullOrWhiteSpace(ctx.MapId))
            return null;

        var night = AmbientPlanner.NightFactor(ctx.Hour);
        if (night < 0.35f || ctx.WeatherRain > 0.35f)
        {
            _wasNight = false;
            return null;
        }

        // Entering dusk/night: wait a gentle initial beat before the first distant owl call.
        if (!_wasNight)
        {
            _wasNight = true;
            _cooldown = Math.Min(_cooldown, NextGap(initial: true));
        }

        // Loud bars and factories mask distant night owls completely.
        var id = ctx.MapId;
        if (id.Equals("interior_bar", StringComparison.OrdinalIgnoreCase)
            || id.Equals("interior_como_tap", StringComparison.OrdinalIgnoreCase)
            || id.Equals("interior_pressworks_factory", StringComparison.OrdinalIgnoreCase))
            return null;

        _cooldown -= dt;
        if (_cooldown > 0f)
            return null;

        _cooldown = NextGap(initial: false);
        var indoor = id.StartsWith("interior", StringComparison.OrdinalIgnoreCase);
        var rainAtten = 1f - Math.Clamp(ctx.WeatherRain / 0.35f, 0f, 1f) * 0.5f;
        var baseVol = indoor ? 0.16f : 0.44f;
        var vol = Math.Clamp(baseVol * night * rainAtten * (0.85f + (float)_rng.NextDouble() * 0.3f), 0.05f, 0.7f);
        var pitch = -0.06f + (float)_rng.NextDouble() * 0.12f;
        var pan = -0.72f + (float)_rng.NextDouble() * 1.44f;
        var variant = _rng.Next(_variants);
        return new NightCall(variant, vol, pitch, pan);
    }

    private float NextGap(bool initial) => initial
        ? 8f + (float)_rng.NextDouble() * 12f
        : MinGapSeconds + (float)_rng.NextDouble() * (MaxGapSeconds - MinGapSeconds);
}
