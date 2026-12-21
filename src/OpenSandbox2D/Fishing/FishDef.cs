using OpenSandbox2D.Seasons;

namespace OpenSandbox2D.Fishing;

/// <summary>How a hooked fish moves inside the catch track.</summary>
public enum FishBehavior
{
    /// <summary>Slow, short drifts. Beginner fish.</summary>
    Smooth,
    /// <summary>Anywhere in the track at any time.</summary>
    Mixed,
    /// <summary>Long, sudden jumps end to end.</summary>
    Dart,
    /// <summary>Hugs the bottom and makes short runs upward.</summary>
    Sinker,
    /// <summary>Hugs the top and makes short dives.</summary>
    Floater
}

/// <summary>One catchable thing from <c>fishing.json</c>. The item id is the fish id. Pure.</summary>
public sealed class FishDef
{
    public string Id { get; init; } = "";
    /// <summary>0 (easy) to 100 (very hard). Drives how often and how hard the fish moves.</summary>
    public float Difficulty { get; init; } = 30f;
    public FishBehavior Behavior { get; init; } = FishBehavior.Mixed;
    /// <summary>Relative pick weight among fish that bite at this hour.</summary>
    public float Weight { get; init; } = 1f;
    /// <summary>Bites from this hour (0–24). With <see cref="ToHour"/> less than this, the window wraps midnight.</summary>
    public float FromHour { get; init; }
    public float ToHour { get; init; } = 24f;
    /// <summary>Length range in centimetres; the catch rolls one.</summary>
    public int MinCm { get; init; } = 10;
    public int MaxCm { get; init; } = 30;
    /// <summary>Junk lands without the reel minigame.</summary>
    public bool Junk { get; init; }
    /// <summary>Seasons when this fish bites; null or empty means year-round.</summary>
    public IReadOnlyList<Season>? Seasons { get; init; }
    /// <summary>Optional per-season weight multiplier (1.0 when omitted).</summary>
    public IReadOnlyDictionary<Season, float>? SeasonWeights { get; init; }

    public bool BitesAt(float hour)
    {
        hour = ((hour % 24f) + 24f) % 24f;
        if (FromHour <= ToHour)
            return hour >= FromHour && hour < ToHour;
        return hour >= FromHour || hour < ToHour;
    }

    public bool BitesIn(Season season) =>
        Seasons is null || Seasons.Count == 0 || Seasons.Contains(season);

    public float SeasonMultiplier(Season season) =>
        SeasonWeights is not null && SeasonWeights.TryGetValue(season, out var mult) ? Math.Max(0f, mult) : 1f;
}
