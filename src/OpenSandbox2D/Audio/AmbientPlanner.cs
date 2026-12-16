namespace OpenSandbox2D.Audio;

/// <summary>Snapshot of the current scene used to choose ambient loop levels. Pure C#.</summary>
public readonly record struct AmbientContext(
    string? MapId,
    float Hour,
    float WaterProximity,
    bool InTitle,
    bool Paused,
    bool FactoryBeltRunning);

/// <summary>
/// Computes target and smoothly crossfaded gains for each ambient soundscape bed. Pure C#, no MonoGame types.
/// </summary>
public sealed class AmbientPlanner
{
    public const string TownDay = "amb_town_day";
    public const string TownNight = "amb_town_night";
    public const string Water = "amb_water";
    public const string Interior = "amb_interior";
    public const string Bar = "amb_bar";
    public const string Factory = "amb_factory";

    public static readonly IReadOnlyList<string> AllIds =
    [
        TownDay, TownNight, Water, Interior, Bar, Factory
    ];

    private const float FadeRate = 0.85f;
    private readonly Dictionary<string, float> _levels = new(StringComparer.OrdinalIgnoreCase);

    public AmbientPlanner()
    {
        foreach (var id in AllIds)
            _levels[id] = 0f;
    }

    public IReadOnlyDictionary<string, float> Levels => _levels;

    public float LevelOf(string id) => _levels.TryGetValue(id, out var v) ? v : 0f;

    /// <summary>Compute steady-state target gains (0..1) for each bed.</summary>
    public static void ComputeTargets(in AmbientContext ctx, Dictionary<string, float> targets)
    {
        foreach (var id in AllIds)
            targets[id] = 0f;

        if (ctx.InTitle)
        {
            targets[TownNight] = 0.5f;
            targets[Water] = 0.16f;
        }
        else if (!string.IsNullOrWhiteSpace(ctx.MapId))
        {
            var id = ctx.MapId;
            if (id.Equals("interior_bar", StringComparison.OrdinalIgnoreCase)
                || id.Equals("interior_como_tap", StringComparison.OrdinalIgnoreCase))
            {
                targets[Bar] = 1f;
            }
            else if (id.Equals("interior_pressworks_factory", StringComparison.OrdinalIgnoreCase))
            {
                targets[Factory] = ctx.FactoryBeltRunning ? 1f : 0.72f;
            }
            else if (id.StartsWith("interior_", StringComparison.OrdinalIgnoreCase))
            {
                targets[Interior] = 1f;
            }
            else
            {
                var night = NightFactor(ctx.Hour);
                targets[TownDay] = (1f - night) * 0.9f;
                targets[TownNight] = night * 0.95f;

                var water = Math.Clamp(ctx.WaterProximity, 0f, 1f);
                if (id.Equals("beach", StringComparison.OrdinalIgnoreCase))
                    water = MathF.Max(0.55f, water);
                targets[Water] = water;
            }
        }

        if (ctx.Paused)
        {
            foreach (var id in AllIds)
                targets[id] *= 0.35f;
        }
    }

    /// <summary>Advance smoothed bed levels toward the context targets.</summary>
    public void Update(in AmbientContext ctx, float dt)
    {
        var targets = new Dictionary<string, float>(AllIds.Count, StringComparer.OrdinalIgnoreCase);
        ComputeTargets(in ctx, targets);
        var step = MathF.Max(0f, dt) * FadeRate;
        foreach (var id in AllIds)
        {
            var cur = _levels[id];
            var tgt = targets[id];
            if (step <= 0f)
                continue;
            _levels[id] = cur < tgt ? MathF.Min(tgt, cur + step) : MathF.Max(tgt, cur - step);
        }
    }

    /// <summary>Smooth 0 (day) .. 1 (night) factor from 24-hour clock.</summary>
    public static float NightFactor(float hour)
    {
        var h = ((hour % 24f) + 24f) % 24f;
        if (h >= 6f && h < 19f)
            return 0f;
        if (h >= 21.5f || h < 4.5f)
            return 1f;
        if (h >= 19f)
            return SmoothStep((h - 19f) / 2.5f);
        return 1f - SmoothStep((h - 4.5f) / 1.5f);
    }

    /// <summary>0..1 proximity to the nearest water tile within <paramref name="radius"/> tiles.</summary>
    public static float WaterProximity(int centerX, int centerY, int width, int height, Func<int, int, bool> isWater, int radius = 8)
    {
        if (radius <= 0)
            return 0f;
        var bestSq = float.MaxValue;
        var minX = Math.Max(0, centerX - radius);
        var maxX = Math.Min(width - 1, centerX + radius);
        var minY = Math.Max(0, centerY - radius);
        var maxY = Math.Min(height - 1, centerY + radius);
        var rSq = radius * radius;

        for (var y = minY; y <= maxY; y++)
        for (var x = minX; x <= maxX; x++)
        {
            var dx = x - centerX;
            var dy = y - centerY;
            var dSq = dx * dx + dy * dy;
            if (dSq > rSq || dSq >= bestSq)
                continue;
            if (isWater(x, y))
                bestSq = dSq;
        }

        if (bestSq == float.MaxValue)
            return 0f;
        var dist = MathF.Sqrt(bestSq);
        var u = 1f - Math.Clamp((dist - 1f) / MathF.Max(1f, radius - 1f), 0f, 1f);
        return u * u;
    }

    private static float SmoothStep(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - 2f * x);
    }
}
