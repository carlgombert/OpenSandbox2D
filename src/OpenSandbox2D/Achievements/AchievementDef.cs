namespace OpenSandbox2D.Achievements;

/// <summary>
/// When an achievement unlocks: the named stat reaches <see cref="AtLeast"/>. Stats are counters
/// ("fish_caught"), bests ("casino_best_win") or distinct counts ("stations_visited"); see <see cref="AchievementStats"/>.
/// </summary>
public sealed class AchievementCondition
{
    public string Stat { get; init; } = "";
    public long AtLeast { get; init; } = 1;

    public long Current(IAchievementStatSource stats, int playerId) => Math.Max(0, stats.Get(playerId, Stat));

    public bool IsMet(IAchievementStatSource stats, int playerId) => Current(stats, playerId) >= AtLeast;
}

/// <summary>One achievement from <c>content/data/achievements.json</c>. Pure.</summary>
public sealed class AchievementDef
{
    public string Id { get; init; } = "";
    /// <summary>English title shown on the toast and the panel.</summary>
    public string Title { get; init; } = "";
    /// <summary>Plain English description of what to do.</summary>
    public string Description { get; init; } = "";
    /// <summary>Sprite id for the panel and toast; defaults to the trophy.</summary>
    public string Icon { get; init; } = AchievementCatalog.DefaultIcon;
    public AchievementCondition Condition { get; init; } = new();
}

/// <summary>One line of the achievements panel for a player.</summary>
public readonly record struct AchievementRow(AchievementDef Def, bool Unlocked, DateTime? UnlockedAtUtc, long Current, long Target)
{
    /// <summary>0..1 toward the target; 1 once unlocked.</summary>
    public float Fraction => Unlocked ? 1f : Target <= 0 ? 0f : Math.Clamp(Current / (float)Target, 0f, 1f);

    /// <summary>Multi-step goals show a "3 / 10" counter while locked.</summary>
    public bool ShowsProgress => !Unlocked && Target > 1;
}

/// <summary>Raised once when a player earns an achievement.</summary>
public readonly record struct AchievementUnlock(int PlayerId, AchievementDef Def, DateTime AtUtc);
