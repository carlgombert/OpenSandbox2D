namespace OpenSandbox2D.Audio;

/// <summary>Snapshot of the current scene used to choose ambient loop levels. Pure C#.</summary>
public readonly record struct AmbientContext(
    string? MapId,
    float Hour,
    float WaterProximity,
    bool InTitle,
    bool Paused,
    bool FactoryBeltRunning,
    float WeatherRain = 0f,
    float WeatherWind = 0f,
    float WeatherGust = 0f,
    bool IsWinter = false,
    bool InArena = false);

/// <summary>
/// Computes target and smoothly crossfaded gains for each ambient soundscape bed. Pure C#, no MonoGame types.
/// </summary>
public sealed class AmbientPlanner
{
    public const string TownDay = "amb_town_day";
    public const string TownNight = "amb_town_night";
    public const string NightCrickets = "amb_night_crickets";
    public const string NightFrogs = "amb_night_frogs";
    public const string Water = "amb_water";
    public const string Interior = "amb_interior";
    public const string Bar = "amb_bar";
    public const string Factory = "amb_factory";
    public const string RainLight = "amb_rain_light";
    public const string RainHeavy = "amb_rain_heavy";
    public const string RainIndoor = "amb_rain_indoor";
    public const string Wind = "amb_wind";

    public static readonly IReadOnlyList<string> AllIds =
    [
        TownDay, TownNight, NightCrickets, NightFrogs, Water, Interior, Bar, Factory,
        RainLight, RainHeavy, RainIndoor, Wind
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
            targets[NightCrickets] = 0.38f;
            targets[Water] = 0.16f;
        }
        else if (ctx.InArena)
        {
            // Arena maps, the lobby and Battle Royale: no town, wildlife or weather beds (gunfire and callouts only).
        }
        else if (!string.IsNullOrWhiteSpace(ctx.MapId))
        {
            var id = ctx.MapId;
            var night = NightFactor(ctx.Hour);
            var rain = Math.Clamp(ctx.WeatherRain, 0f, 1f);
            var critterRainDuck = 1f - Math.Clamp(rain * 1.4f, 0f, 0.9f);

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
                // No night wildlife indoors: the room tone alone.
            }
            else
            {
                var rainDuck = 1f - rain * 0.45f;
                targets[TownDay] = (1f - night) * 0.9f * rainDuck;
                targets[TownNight] = night * 0.6f * rainDuck;

                var water = Math.Clamp(ctx.WaterProximity, 0f, 1f);
                if (id.Equals("beach", StringComparison.OrdinalIgnoreCase))
                    water = MathF.Max(0.55f, water);
                targets[Water] = water;

                // Stardew-style dusk/night wildlife ambience (silent in winter, ducked when raining).
                if (!ctx.IsWinter && night > 0.01f)
                {
                    targets[NightCrickets] = night * 0.5f * critterRainDuck;
                    var frogPresence = water > 0.05f ? MathF.Max(0.30f, water) : 0f;
                    if (id.Equals("north_meadow", StringComparison.OrdinalIgnoreCase) ||
                        id.Equals("farm", StringComparison.OrdinalIgnoreCase))
                        frogPresence = MathF.Max(frogPresence, 0.35f);
                    targets[NightFrogs] = night * frogPresence * 0.42f * critterRainDuck;
                }
            }

            // Weather beds: crisp rain & wind outdoors; warm muffled rain-on-windows and faint wind indoors.
            var wind = Math.Clamp(ctx.WeatherWind, 0f, 1.5f);
            var gust = Math.Clamp(ctx.WeatherGust, 0f, 1f);
            var isIndoor = id.StartsWith("interior", StringComparison.OrdinalIgnoreCase);
            if (isIndoor)
            {
                if (rain > 0.02f)
                    targets[RainIndoor] = Math.Clamp(0.28f + rain * 0.72f, 0f, 1f);
                var windDrive = Math.Clamp((wind - 0.35f) * 0.6f + gust * 0.25f, 0f, 1f);
                if (windDrive > 0.04f)
                    targets[Wind] = windDrive * 0.24f;
            }
            else
            {
                if (rain > 0.02f)
                {
                    var light = Math.Clamp(rain * 1.9f, 0f, 1f) * (1f - Math.Clamp((rain - 0.55f) * 1.2f, 0f, 0.55f));
                    var heavy = Math.Clamp((rain - 0.32f) / 0.68f, 0f, 1f);
                    targets[RainLight] = light;
                    targets[RainHeavy] = heavy;
                }

                var windDrive = Math.Clamp((wind - 0.22f) * 0.85f + gust * 0.45f, 0f, 1f);
                if (windDrive > 0.02f)
                    targets[Wind] = windDrive;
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

    /// <summary>Smooth 0 (day) .. 1 (night) factor from 24-hour clock. Dusk swells in starting at 18:00.</summary>
    public static float NightFactor(float hour)
    {
        var h = ((hour % 24f) + 24f) % 24f;
        if (h >= 6f && h < 18f)
            return 0f;
        if (h >= 21.5f || h < 4.5f)
            return 1f;
        if (h >= 18f)
            return SmoothStep((h - 18f) / 3.5f);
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
